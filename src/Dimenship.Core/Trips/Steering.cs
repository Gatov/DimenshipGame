using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Trips;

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
    public long Speed => FieldPoint.Length(X, Y);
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
/// below none is: a <see cref="long"/> holds the square of 3 × 10^9 mm, and two fliers at <see cref="FastestSpeed"/> are
/// nearer than that after <see cref="FieldRules.LongestWork"/> ticks, with room for where they started and for the flight
/// home. The tests hold the two numbers to it, so a longer trip or a faster flier fails there.
/// </para>
/// </summary>
public static class Steering
{
    /// <summary>The fastest any flier goes, a kilometre a tick, which keeps the sums inside a <see cref="long"/>.</summary>
    public const long FastestSpeed = 1_000_000;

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
    /// <para>
    /// It has no drag, which every way of flying at a target has: it chooses its speed, and its top speed is a cap.
    /// </para>
    /// </summary>
    public static Flier Reach(Flier flier, FieldPoint place, long acceleration, long topSpeed)
    {
        Check(flier, acceleration, topSpeed);
        checked
        {
            var line = Line.Of(place.X - flier.At.X, place.Y - flier.At.Y);
            if (line.Length <= acceleration && flier.Velocity.Speed <= acceleration)
            {
                return Flier.AtRest(place);
            }

            FieldVelocity wanted = default;
            if (line.Length > 0)
            {
                wanted = line.Split(Math.Min(topSpeed, Math.Min(Stopping(line.Length, acceleration), line.Length)), 0);
            }

            return Moved(flier, flier.Velocity, Held(Less(wanted, flier.Velocity), acceleration), topSpeed);
        }
    }

    /// <summary>
    /// The flier one tick later, going round its target at a range. The range is the best one of the flier's weapon, and
    /// the weapon alone sets it.
    /// <para>
    /// The circle is reckoned as the target sees it, and the target is taken to keep its velocity for the tick. Steered by
    /// where the target stands alone, a flier swings in and out behind one that runs, and of two
    /// that circle each other neither gets the distance it wants. A target that flies is left half of the correction, so
    /// behind one that runs straight and fast, which makes none of it, a flier still swings some.
    /// </para>
    /// <para>
    /// The thrusters are at full on every tick, and a drag takes a share of the velocity, the acceleration over the top
    /// speed. Thrust held straight therefore ends at the top speed. On a circle part of the thrust goes into turning, less
    /// is left to push against the drag, and the flier slows by itself: a smaller circle is a slower one, and nothing here
    /// chooses a speed for it. Without the drag a flier that never brakes could never slow down, and would be thrown off
    /// every tight circle.
    /// </para>
    /// <para>
    /// Where the thrust points is all that is chosen. Where a full thrust can put the flier on the circle this tick, it
    /// goes there, at the place further round; round a target that flies too it goes half the way, and leaves the target its share
    /// (<see cref="Meant"/>). From outside it makes for the edge of the circle and not its middle,
    /// which can hold a flier just outside its range back from the place it could have reached. From too deep inside it
    /// pushes straight away from its target as it now stands: pushed away from where it would have coasted to, two fast
    /// fliers that circle each other swing in and out and never settle.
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
        Check(targetVelocity, range);
        checked
        {
            var velocity = flier.Velocity;
            var coast = Coast(velocity, acceleration, topSpeed);

            // As the target sees it.
            var going = Less(velocity, targetVelocity);
            var drift = Less(coast, targetVelocity);

            var line = Line.Of(target.X - flier.At.X, target.Y - flier.At.Y);
            var side = line.X * going.Y - line.Y * going.X < 0 ? -1 : 1;
            var thrust = line.Length == 0
                ? new FieldVelocity(acceleration, 0)
                : range < acceleration
                    ? ShortThrust(drift, line, side, range, acceleration, topSpeed)
                    : FullThrust(
                        going,
                        drift,
                        line,
                        side,
                        range,
                        Meant(line, going, targetVelocity.Speed > 0, range),
                        targetVelocity.Speed * acceleration / topSpeed,
                        acceleration,
                        topSpeed);

            return Moved(flier, coast, thrust, topSpeed);
        }
    }

    /// <summary>
    /// The flier one tick later, going straight at its target to a range and holding it there (fighter programs spec, Decision 16):
    /// every push is along the line to the target, out as well as in, and none is across it. What the flier had across the line dies
    /// with the drag, so it stands still before a target that does, and one that flies round it is let go round.
    /// <para>
    /// The speed it wants toward its range is the largest it can still stop from, as in <see cref="Reach"/>, reckoned as the target
    /// sees it, and up to its own top speed and the target's speed together, since a target that comes on closes the gap as well. It makes up what the drag took along
    /// the line, or it would lag behind a target that runs.
    /// </para>
    /// <para>
    /// A target that flies is left half of the correction, for the reason <see cref="Meant"/> gives: two that fly head on at each other
    /// would each make the whole of it, and undo it on the next tick. Behind a target that makes none of it, a flier takes a few ticks
    /// longer to come to its range and may pass it by a little.
    /// </para>
    /// </summary>
    public static Flier HeadOn(
        Flier flier,
        FieldPoint target,
        FieldVelocity targetVelocity,
        long range,
        long acceleration,
        long topSpeed)
    {
        Check(flier, acceleration, topSpeed);
        Check(targetVelocity, range);
        checked
        {
            var coast = Coast(flier.Velocity, acceleration, topSpeed);
            var line = Line.Of(target.X - flier.At.X, target.Y - flier.At.Y);
            if (line.Length == 0)
            {
                return Moved(flier, coast, new FieldVelocity(acceleration, 0), topSpeed);
            }

            var gap = line.Length - range;
            var left = Math.Abs(gap);
            var closing = Math.Sign(gap) * Math.Min(topSpeed + targetVelocity.Speed, Math.Min(Stopping(left, acceleration), left));
            var drift = Less(coast, targetVelocity);
            var push = closing - (drift.X * line.X + drift.Y * line.Y) / line.Length;
            if (targetVelocity.Speed > 0)
            {
                push /= 2;
            }

            return Moved(flier, coast, line.Split(Math.Clamp(push, -acceleration, acceleration), 0), topSpeed);
        }
    }

    /// <summary>
    /// The flier one tick later, at full thrust straight away from where its target is, with the drag of a flier that fights, so it ends
    /// at its top speed. It knows no distance to stop at: that is the program's to say (fighter programs spec, Decision 16). On its target
    /// it pushes along X, as <see cref="Circle"/> does.
    /// </summary>
    public static Flier Away(Flier flier, FieldPoint target, long acceleration, long topSpeed)
    {
        Check(flier, acceleration, topSpeed);
        var line = Line.Of(checked(target.X - flier.At.X), checked(target.Y - flier.At.Y));
        return Moved(
            flier,
            Coast(flier.Velocity, acceleration, topSpeed),
            line.Length == 0 ? new FieldVelocity(acceleration, 0) : line.Split(-acceleration, 0),
            topSpeed);
    }

    /// <summary>The largest speed from which a flier can still stop in a distance, braking by whole ticks and counting the one in hand.</summary>
    private static long Stopping(long distance, long acceleration) => checked(
        (FieldPoint.Root(acceleration * acceleration + 8 * acceleration * distance) - acceleration) / 2);

    /// <summary>
    /// How far from its target a flier means to be at the end of this tick. Of one that stands, its range. Of one that flies, half way from where the two are to
    /// the range, with half of what it was gaining or losing still in hand.
    /// <para>
    /// The other half is left to the target. Of two that circle each other each takes the other to fly straight on, so both would make the whole
    /// correction, the gap would change by twice what it should, and next tick they would undo it: their thrust turned right round on every tick, and
    /// they shook where they should have flown.
    /// </para>
    /// </summary>
    private static long Meant(Line line, FieldVelocity going, bool flies, long range)
    {
        checked
        {
            return flies
                ? Math.Max(1, range + ((line.Length - range) / 2) + ((line.Length - Line.Of(line.X + going.X, line.Y + going.Y).Length) / 2))
                : range;
        }
    }

    /// <summary>
    /// A full thrust, pointed for the circle. <paramref name="line"/> is the one to the target, <paramref name="going"/>
    /// the flier's velocity as its target sees it, <paramref name="drift"/> what the drag leaves of that, and <paramref name="next"/> how far off it
    /// means to end the tick (<see cref="Meant"/>). The thrust is
    /// split along and across the line to the target from where the flier would drift to: the places a full thrust can
    /// reach are a circle round that one, and where it cuts the circle at that distance is where the flier goes.
    /// <para>
    /// <paramref name="targetThrust"/> is what the target pushes to keep its speed, 0 of one that stands. Two that circle each other turn the line between
    /// them together, so each gives only its share of the turn, or both would give the whole and the circle would close to a fraction of the range.
    /// </para>
    /// </summary>
    private static FieldVelocity FullThrust(
        FieldVelocity going, FieldVelocity drift, Line line, int side, long range, long next, long targetThrust, long acceleration, long topSpeed)
    {
        checked
        {
            // Too deep inside to reach the circle. This also takes the flier that would coast exactly onto its target,
            // which has no line from there to split a thrust along.
            var from = Line.Of(line.X - drift.X, line.Y - drift.Y);
            if (from.Length + acceleration <= next)
            {
                return line.Split(-acceleration, 0);
            }

            var inward =
                (from.Length * from.Length + acceleration * acceleration - next * next) / (2 * from.Length);
            inward = inward * acceleration / (acceleration + targetThrust);
            if (line.Length > range)
            {
                // No faster toward the target than flying at the circle's edge would take it, and never less than the
                // circle itself turns it inward, or a flier just outside its range would drift off.
                var speed = going.Speed;
                var edge = Math.Max(
                    topSpeed * FieldPoint.Root(line.Length * line.Length - range * range) / line.Length,
                    speed * speed / (2 * range));
                inward = Math.Min(inward, edge - (drift.X * line.X + drift.Y * line.Y) / line.Length);
            }

            inward = Math.Clamp(inward, -acceleration, acceleration);
            return from.Split(inward, side * FieldPoint.Root(acceleration * acceleration - inward * inward));
        }
    }

    /// <summary>
    /// The thrust round a circle smaller than one tick's thrust: what turns the drift into a speed of the range a tick
    /// that ends on the circle, and a full one where that is not enough, as it is on the whole way in.
    /// </summary>
    private static FieldVelocity ShortThrust(
        FieldVelocity drift, Line line, int side, long range, long acceleration, long topSpeed)
    {
        checked
        {
            var closing = Math.Min(topSpeed, line.Length / 2);
            var across = closing >= range ? 0 : side * FieldPoint.Root(range * range - closing * closing);
            return Held(Less(line.Split(closing, across), drift), acceleration);
        }
    }

    /// <summary>What the drag of a flier that fights leaves of its velocity.</summary>
    private static FieldVelocity Coast(FieldVelocity velocity, long acceleration, long topSpeed) => checked(new FieldVelocity(
        velocity.X - velocity.X * acceleration / topSpeed,
        velocity.Y - velocity.Y * acceleration / topSpeed));

    /// <summary>
    /// What the thruster gave a flier that went from <paramref name="before"/> to <paramref name="to"/> in a tick, which is the way it was turned: the
    /// change of its velocity, and what the drag took of it where it <paramref name="circles"/>, or flies at a target another way. Read off the two and kept nowhere, so
    /// a drawing asks here and has no sum of its own. By where the flier got to and not by how it then went, since one shot down on
    /// that tick is at rest from its end and still flew it.
    /// </summary>
    public static FieldVelocity Thrust(Flier before, FieldPoint to, long acceleration, long topSpeed, bool circles) => Less(
        checked(new FieldVelocity(to.X - before.At.X, to.Y - before.At.Y)),
        circles ? Coast(before.Velocity, acceleration, topSpeed) : before.Velocity);

    /// <summary>
    /// The place a flier is drawn at, so many thousandths of the way from one tick to the next: on the straight line
    /// between its two places, each axis rounding toward the earlier one. A moment before the tick is its start and one
    /// past it its end. <see cref="FieldRun.Place"/> asks here for a fight, as it asks <see cref="Flight.Place"/> for a leg, and the
    /// drawing asks nobody but the run, so that a flier is never drawn somewhere the kernel does not have it.
    /// </summary>
    public static FieldPoint Between(Flier before, Flier after, long milliTick)
    {
        var moment = Math.Clamp(milliTick, 0, Units.MilliPerTick);
        return checked(new FieldPoint(
            before.At.X + (after.At.X - before.At.X) * moment / Units.MilliPerTick,
            before.At.Y + (after.At.Y - before.At.Y) * moment / Units.MilliPerTick));
    }

    /// <summary>
    /// The flier a tick on: what it keeps of its velocity and the change to it, held to the top speed, and its place moved
    /// by the two. The hold is against rounding, which could leave a speed a millimetre over and have the next tick refuse
    /// the flier.
    /// </summary>
    private static Flier Moved(Flier flier, FieldVelocity kept, FieldVelocity change, long topSpeed)
    {
        checked
        {
            var velocity = Held(new FieldVelocity(kept.X + change.X, kept.Y + change.Y), topSpeed);
            return new Flier(new FieldPoint(flier.At.X + velocity.X, flier.At.Y + velocity.Y), velocity);
        }
    }

    /// <summary>A velocity, or a change of one, cut down to a length where it is over it, its direction kept.</summary>
    private static FieldVelocity Held(FieldVelocity velocity, long most)
    {
        var line = Line.Of(velocity.X, velocity.Y);
        return line.Length > most ? line.Split(most, 0) : velocity;
    }

    private static FieldVelocity Less(FieldVelocity velocity, FieldVelocity other) =>
        checked(new FieldVelocity(velocity.X - other.X, velocity.Y - other.Y));

    /// <summary>
    /// Refuses numbers no flier can have, by name. Content could get any of them wrong, and a flier that never arrives
    /// would hang the launch that works its trip out.
    /// </summary>
    private static void Check(Flier flier, long acceleration, long topSpeed)
    {
        if (acceleration is < FieldRules.LeastAcceleration or > FieldRules.LongestDistance)
        {
            throw new ArgumentOutOfRangeException(
                nameof(acceleration),
                acceleration,
                $"A flier's acceleration is {FieldRules.LeastAcceleration} to {FieldRules.LongestDistance}.");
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

    /// <summary>Refuses a range no weapon has and a target faster than any flier, by name.</summary>
    private static void Check(FieldVelocity targetVelocity, long range)
    {
        if (range is < 1 or > FieldRules.LongestDistance)
        {
            throw new ArgumentOutOfRangeException(
                nameof(range), range, $"A flier fights at a range of 1 to {FieldRules.LongestDistance}.");
        }

        if (targetVelocity.Speed > FastestSpeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetVelocity), targetVelocity, $"A target goes no faster than {FastestSpeed}.");
        }
    }

    /// <summary>
    /// A line from the flier and its length, rounded down. The two go together, and every sum over them is checked, here or in
    /// <see cref="FieldPoint.Length"/>: <c>checked</c> covers only the text it stands round, so a copy of one of these sums outside it would wrap.
    /// </summary>
    private readonly record struct Line(long X, long Y, long Length)
    {
        public static Line Of(long x, long y) => new(x, y, FieldPoint.Length(x, y));

        /// <summary>
        /// So much along the line and so much across it, a quarter turn on, as a velocity. A line of no length has no
        /// direction, and its caller answers for it first.
        /// </summary>
        public FieldVelocity Split(long along, long across) => checked(new FieldVelocity(
            (X * along - Y * across) / Length, (Y * along + X * across) / Length));
    }
}
