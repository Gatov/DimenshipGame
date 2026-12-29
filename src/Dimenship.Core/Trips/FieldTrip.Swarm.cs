using Dimenship.Core.Content;
using Dimenship.Core.Programs;

namespace Dimenship.Core.Trips;

/// <summary>
/// A field two crews fly (drone swarm spec, Decisions 1, 11 and 12): ours and the swarm. Both are <see cref="Unit"/>s, each
/// runs its own program through <see cref="RuleRunner"/>, and <see cref="Steering"/> moves both.
/// <para>
/// A flier engaged with another runs its program on every tick, since whatever it was engaged for changes under it, and one
/// on its way to a rock or home flies there first, as a miner does. A bot going home is therefore not asked again until it
/// docks, whoever follows it. A drone has no dock: its way home is a circle round the ship, which it flies until it has somebody
/// to fight, and it is asked on every tick of that too.
/// </para>
/// <para>
/// A drone sees what is inside the ring and nothing else (<see cref="SwarmRules.Guards"/>). The craft lies outside it, so a
/// bot at its dock is never seen, and a target that leaves the ring is dropped before the drone's program runs, which then
/// finds that it has none. To either crew one that is down is no longer there.
/// </para>
/// </summary>
internal sealed partial class FieldTrip
{
    /// <summary>
    /// A drone's cycle. It is the bot's own, less all that a report and a trace say of a bot: nobody tells the player what a
    /// drone was thinking.
    /// </summary>
    private void Decide(Drone drone, long tick)
    {
        if (drone.Target is { } held && !Sees(drone, OthersOf(drone)[held.Number - 1]))
        {
            drone.Target = null;
        }

        var cycle = new Cycle(this, drone);
        RuleRunner.Run(drone.Program, cycle);
        if (drone.Target is { } target)
        {
            Engage(drone, tick, target);
        }
        else if (cycle.GoHome)
        {
            if (drone.Doing != LegKind.Patrol)
            {
                drone.Begin(LegKind.Patrol, tick, BotLeg.OpenSpace, drone.Motion.At);
            }
        }
        else
        {
            drone.Stand(tick);
        }
    }

    private IReadOnlyList<Unit> CrewOf(Unit unit) => unit is Bot ? _bots : _drones;

    private IReadOnlyList<Unit> OthersOf(Unit unit) => unit is Bot ? _drones : _bots;

    /// <summary>Whether a flier may target one of the other crew that is not down: a bot any drone, and a drone a bot inside the ring.</summary>
    private bool Sees(Unit unit, Unit other) => !other.IsDown && (unit is Bot || _rules.Swarm!.Guards(other.Motion.At));

    /// <summary>Goes on with the leg it has while the target is the same, so that a fight is one leg and not one a tick.</summary>
    private static void Engage(Unit unit, long tick, Target enemy)
    {
        if (!unit.IsEngaging(enemy.Number))
        {
            unit.Begin(LegKind.Engage, tick, enemy.Number, unit.Motion.At);
        }
    }

    /// <summary>
    /// The other crew's fliers a unit may target, by their number: a drone's place in the swarm and a bot's in the crew, from
    /// 1. A bot reads how much a drone can still take and a drone how much a bot can: neither is told what of it is broken.
    /// </summary>
    private List<TargetCandidate> Enemies(Unit unit, TargetKindId kind)
    {
        var others = OthersOf(unit);
        var locks = Locks(unit, kind, others.Count);
        var candidates = new List<TargetCandidate>(others.Count);
        for (var number = 1; number <= others.Count; number++)
        {
            var other = others[number - 1];
            if (Sees(unit, other))
            {
                candidates.Add(new TargetCandidate(number, new Dictionary<string, long>
                {
                    [TargetProperties.Distance.Id] = unit.Motion.At.DistanceTo(other.Motion.At),
                    [TargetProperties.Locks.Id] = locks[number],
                    [SwarmRules.StrengthProperty] = other.Strength,
                }, NoTags));
            }
        }

        return candidates;
    }

    /// <summary>
    /// A tick of every flier's flight. Each is worked out from where all of them were as the tick began, and only then is any
    /// of them moved: stepped one after another, whoever came later would steer by where the others had already gone.
    /// </summary>
    private void Steer(SwarmRules swarm)
    {
        var next = Array.ConvertAll(_units, unit => Next(unit, swarm));
        for (var i = 0; i < _units.Length; i++)
        {
            _units[i].Move(next[i]);
        }
    }

    /// <summary>
    /// Round its target, round the ship, to where it is bound, or to a stand: a flier left with nothing to do in the middle of a fight still
    /// has its velocity, and brakes by making for wherever it is.
    /// </summary>
    private Flier Next(Unit unit, SwarmRules swarm)
    {
        // Only these fly. A bot kept aboard for want of thrust has an acceleration Steering refuses, and it never begins one.
        if (unit.Doing is not (LegKind.Engage or LegKind.Patrol or LegKind.Fly or LegKind.Hover))
        {
            return unit.Motion;
        }

        var topSpeed = Steering.TopSpeed(unit.Acceleration, swarm.SprintTicks);
        if (unit.Doing == LegKind.Patrol)
        {
            return Steering.Circle(unit.Motion, swarm.Ship, default, swarm.PatrolOf(unit.Home), unit.Acceleration, topSpeed);
        }

        if (unit.Doing != LegKind.Engage)
        {
            return Steering.Reach(unit.Motion, unit.Heading, unit.Acceleration, topSpeed);
        }

        var enemy = OthersOf(unit)[unit.Target!.Value.Number - 1].Motion;
        return Steering.Circle(unit.Motion, enemy.At, enemy.Velocity, unit.Range, unit.Acceleration, topSpeed);
    }

    /// <summary>One drone of the swarm, home where it was grown, which is where its circle round the ship begins.</summary>
    private sealed class Drone(FacilityProgram program, FieldPoint home, DroneDefinition definition) : Unit(program, home, steered: true)
    {
        public override long Acceleration => definition.Acceleration;

        private long _left = definition.Strength;

        public override WeaponPart Weapon => definition.Weapon;

        public override long Strength => _left;

        public void Take(long damage) => _left = Math.Max(0, _left - damage);
    }
}
