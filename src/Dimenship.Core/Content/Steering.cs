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
/// flier steps a tick at a time, changing its velocity by no more than its acceleration and what a drag takes.
/// <see cref="Flight"/> stays the way a flight from rest to rest is flown, which is planned whole and suits a rock that
/// does not move; a target that moves and circles back leaves nothing to plan.
/// <para>
/// Distances are in millimetres, speeds in millimetres per tick and accelerations in millimetres per tick per tick. No
/// angle is worked out, and every division rounds toward zero, so a mirrored flier flies the mirrored path, except
/// where <see cref="Circle"/> has to choose a side for one that has none. Rounding down instead would make one side of
/// a fight faster than the other.
/// </para>
/// <para>
/// Every sum is checked: one too large throws, and never wraps round into a flier beside the craft. Within the bounds
/// below none is. In <see cref="FieldRules.LongestWork"/> ticks two fliers at <see cref="FastestSpeed"/> get
/// 1.8 × 10^9 mm apart, whose square is 3.3 × 10^18. A <see cref="long"/> holds the square of 3 × 10^9 mm, which leaves
/// room for where they started and for the flight home after the work. A longer trip or a faster flier needs this
/// looked at.
/// </para>
/// </summary>
public static class Steering
{
    /// <summary>
    /// The least acceleration a flier may have. At an acceleration of 1 a tick's turn can round to nothing on both axes,
    /// and the flier never moves; this keeps well clear of that.
    /// </summary>
    public const long LeastAcceleration = 100;

    /// <summary>The fastest any flier goes, a kilometre a tick, which keeps the sums inside a <see cref="long"/>.</summary>
    public const long FastestSpeed = 1_000_000;

    private const long MilliTick = 1000;

    /// <summary>
    /// The top speed of a flier: so many ticks of its acceleration, and never over <see cref="FastestSpeed"/>.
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

    /// <summary>
    /// The flier one tick later, going round its target at a range. The range is the best one of the flier's weapon, and
    /// the weapon alone sets it.
    /// <para>
    /// The circle is reckoned as the target sees it, and the target is taken to keep its velocity for the tick. Steered by
    /// where the target stands alone, a flier swings in and out by a third of its range behind one that runs, and of two
    /// that circle each other neither gets the distance it wants.
    /// </para>
    /// <para>
    /// The thrusters are at full on every tick, and a drag takes a share of the velocity, the acceleration over the top
    /// speed. Thrust held straight therefore ends at the top speed. On a circle part of the thrust goes into turning, less
    /// is left to push against the drag, and the flier slows by itself: a smaller circle is a slower one, and nothing here
    /// chooses a speed for it. Without the drag a flier that never brakes could never slow down, and would be thrown off
    /// every tight circle. <see cref="Reach"/> still flies by other rules: it chooses its speed, brakes for its place and
    /// has no drag.
    /// </para>
    /// <para>
    /// Where the thrust points is all that is chosen. If a full thrust can put the flier on the circle this tick, it does,
    /// at the place further round. From further out the flier makes for the edge of the circle and not its middle. From
    /// too deep inside it pushes straight away from its target as it now stands: pushed away from where it would have
    /// coasted to, two fast fliers that circle each other swing in and out and never settle.
    /// </para>
    /// <para>
    /// The drag alone is against the flier's own velocity, or a running target would tow its chaser past its top speed. So a
    /// flier falls behind a target that runs nearly as fast as it can, and loses a faster one.
    /// </para>
    /// <para>
    /// It does not brake for its range, so a flier whose top speed is many times its acceleration comes inside the range as
    /// it arrives, and at the extreme passes its target, before it settles.
    /// </para>
    /// <para>
    /// A range shorter than one tick's thrust is the one exception. A full thrust from a place on so small a circle ends
    /// beyond it or on its far side, and the flier would jump through its target every tick. There, and only there, it goes
    /// round at the range each tick, a sixth of the way, and thrusts no harder than that takes.
    /// </para>
    /// <para>
    /// It goes round the side it is already going, or a flier would turn back on itself as its target passed, and
    /// anticlockwise when it is going straight at its target or standing (as the scene draws it, with Y running down). On
    /// its target there is no line to go by, and it thrusts along X.
    /// </para>
    /// <para>
    /// <paramref name="target"/> and <paramref name="targetVelocity"/> are where the target is and how it goes at the start
    /// of the tick, the velocity nothing for one that stands. Of two fliers that circle each other the caller steps both
    /// from what they were then, so the order it steps them in changes nothing; one stepped from where the other has just
    /// gone would have a tick's advantage for being declared later.
    /// </para>
    /// </summary>
    public static Flier Circle(
        Flier flier,
        FieldPoint target,
        FieldVelocity targetVelocity,
        long range,
        long acceleration,
        long topSpeed)
    {
        Check(flier, acceleration, topSpeed);
        if (range is < 1 or > FieldRules.LongestDistance)
        {
            throw new ArgumentOutOfRangeException(
                nameof(range), range, $"A flier circles at a range of 1 to {FieldRules.LongestDistance}.");
        }

        if (targetVelocity.Speed > FastestSpeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetVelocity), targetVelocity, $"A target goes no faster than {FastestSpeed}.");
        }

        checked
        {
            // The drag is against the flier's own velocity. All else is how it goes as its target sees it.
            var velocity = flier.Velocity;
            var coast = new FieldVelocity(
                velocity.X - velocity.X * acceleration / topSpeed,
                velocity.Y - velocity.Y * acceleration / topSpeed);
            var going = new FieldVelocity(velocity.X - targetVelocity.X, velocity.Y - targetVelocity.Y);
            var drift = new FieldVelocity(coast.X - targetVelocity.X, coast.Y - targetVelocity.Y);

            var (x, y) = (target.X - flier.At.X, target.Y - flier.At.Y);
            var distance = FieldPoint.Root(x * x + y * y);
            var side = x * going.Y - y * going.X < 0 ? -1 : 1;
            var thrust = distance == 0
                ? new FieldVelocity(acceleration, 0)
                : range < acceleration
                    ? ShortThrust(drift, x, y, distance, side, range, acceleration, topSpeed)
                    : FullThrust(going, drift, x, y, distance, side, range, acceleration, topSpeed);

            var after = Held(coast.X + thrust.X, coast.Y + thrust.Y, topSpeed);
            return new Flier(new FieldPoint(flier.At.X + after.X, flier.At.Y + after.Y), after);
        }
    }

    /// <summary>
    /// A full thrust, pointed for the circle. <paramref name="x"/> and <paramref name="y"/> are the line to the target.
    /// <paramref name="going"/> is the flier's velocity as its target sees it, and <paramref name="drift"/> what the drag
    /// leaves of it. The thrust is split along and across the line to the target from where the flier would drift to: the
    /// places a full thrust can reach are a circle round that one, and where it cuts the circle at the range is where the
    /// flier goes.
    /// </summary>
    private static FieldVelocity FullThrust(
        FieldVelocity going,
        FieldVelocity drift,
        long x,
        long y,
        long distance,
        int side,
        long range,
        long acceleration,
        long topSpeed)
    {
        checked
        {
            var (fromX, fromY) = (x - drift.X, y - drift.Y);
            var left = FieldPoint.Root(fromX * fromX + fromY * fromY);

            // Too deep inside to reach the circle. This also takes the flier that would coast exactly onto its target,
            // which has no line from there to split a thrust along.
            if (left + acceleration <= range)
            {
                return new FieldVelocity(-x * acceleration / distance, -y * acceleration / distance);
            }

            var inward = (left * left + acceleration * acceleration - range * range) / (2 * left);
            if (distance > range)
            {
                // No faster toward the target than flying at the circle's edge would take it, and never less than the
                // circle itself turns it inward, or a flier just outside its range would drift off.
                var speed = going.Speed;
                var edge = Math.Max(
                    topSpeed * FieldPoint.Root(distance * distance - range * range) / distance,
                    speed * speed / (2 * range));
                inward = Math.Min(inward, edge - (drift.X * x + drift.Y * y) / distance);
            }

            inward = Math.Clamp(inward, -acceleration, acceleration);
            var onward = side * FieldPoint.Root(acceleration * acceleration - inward * inward);
            return new FieldVelocity(
                (fromX * inward - fromY * onward) / left, (fromY * inward + fromX * onward) / left);
        }
    }

    /// <summary>
    /// The thrust round a circle smaller than one tick's thrust: what turns the drift into a speed of the range a tick
    /// that ends on the circle, and a full one where that is not enough, as it is on the whole way in.
    /// </summary>
    private static FieldVelocity ShortThrust(
        FieldVelocity drift, long x, long y, long distance, int side, long range, long acceleration, long topSpeed)
    {
        checked
        {
            var closing = Math.Min(topSpeed, distance / 2);
            var across = closing >= range ? 0 : side * FieldPoint.Root(range * range - closing * closing);
            var wantedX = (x * closing - y * across) / distance;
            var wantedY = (y * closing + x * across) / distance;
            return Held(wantedX - drift.X, wantedY - drift.Y, acceleration);
        }
    }

    /// <summary>
    /// The place a flier is drawn at, so many thousandths of the way from one tick to the next: on the straight line
    /// between its two places, each axis rounding toward the earlier one. A moment before the tick is its start and one
    /// past it its end. The kernel and the drawing both ask here, as they ask <see cref="Flight.Place"/>, so that a flier
    /// is never drawn somewhere the kernel does not have it.
    /// </summary>
    public static FieldPoint Between(Flier before, Flier after, long milliTick)
    {
        var moment = Math.Clamp(milliTick, 0, MilliTick);
        return checked(new FieldPoint(
            before.At.X + (after.At.X - before.At.X) * moment / MilliTick,
            before.At.Y + (after.At.Y - before.At.Y) * moment / MilliTick));
    }

    /// <summary>The flier a tick on: its velocity turned toward the one wanted, and its place moved by it.</summary>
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
            var change = Held(wantedX - now.X, wantedY - now.Y, acceleration);
            return Held(now.X + change.X, now.Y + change.Y, topSpeed);
        }
    }

    /// <summary>A velocity, or a change of one, cut down to a length where it is over it, its direction kept.</summary>
    private static FieldVelocity Held(long x, long y, long most)
    {
        checked
        {
            var length = FieldPoint.Root(x * x + y * y);
            return length > most ? new(x * most / length, y * most / length) : new(x, y);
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
