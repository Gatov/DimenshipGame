using Dimenship.Core.Content;
using Dimenship.Core.Programs;

namespace Dimenship.Core.Trips;

/// <summary>
/// A field two crews fly (drone swarm spec, Decisions 1, 11 and 12): ours and the swarm. Both are <see cref="Unit"/>s, each
/// runs its own program through <see cref="RuleRunner"/>, and <see cref="Steering"/> moves both.
/// <para>
/// A flier engaged with another runs its program on every tick, since whatever it was engaged for changes under it, and one
/// on its way to a rock or home flies there first, as a miner does. A bot sent home by <c>return to craft</c> is therefore not asked again
/// until it docks, whoever follows it, and one whose tactic is retreat is asked on every tick of the way (fighter programs spec, Decision
/// 18). A drone has no dock: its way home, by either word, is a circle round the ship, which it flies until it has somebody
/// to fight, and it is asked on every tick of that too.
/// </para>
/// <para>
/// A drone sees what is inside the ring (<see cref="SwarmRules.Guards"/>), and outside it whoever can shoot at its swarm (fighter programs
/// spec, Decision 2): a bot whose target is one of its drones, in reach of the bot's gun, with a gun that can fire. Without the second a
/// bot could stand outside the ring and shoot at drones that never answered. A bot at its dock has no target and the craft lies outside
/// the ring, so one there is never seen. A target no longer seen is dropped before the drone's program runs, which then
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
        var retreats = cycle.Flown == Maneuver.Retreat;
        if (retreats)
        {
            drone.Target = null;
        }

        if (drone.Target is { } target)
        {
            Engage(drone, tick, target, cycle);
        }
        else if (cycle.GoHome || retreats)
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

    /// <summary>
    /// Whether a flier may target one of the other crew that is not down: a bot any drone, and a drone a bot inside the ring or one that can
    /// shoot at the swarm. The bots have decided by the time a drone asks, so the target asked about is this tick's.
    /// </summary>
    private bool Sees(Unit unit, Unit other) => !other.IsDown && (unit is Bot || _rules.Swarm!.Guards(other.Motion.At) || CanShootAtTheSwarm(other));

    /// <summary>Whether a bot has a drone in reach of a gun that can fire. A gun still loading can: the next shot is a few ticks off.</summary>
    private bool CanShootAtTheSwarm(Unit bot) =>
        EnemyOf(bot) is { } enemy && !bot.CannotFire && bot.Weapon!.Reaches(bot.Motion, OthersOf(bot)[enemy - 1].Motion);

    private bool IsEnemy(TargetKindId kind) => _rules.Swarm is { } swarm && kind == swarm.Kind;

    /// <summary>The number of the flier a unit has as its target, or null where that is nobody: it has none, or it is a rock or scrap.</summary>
    private int? EnemyOf(Unit unit) => unit.Target is { } target && IsEnemy(target.Kind) ? target.Number : null;

    /// <summary>
    /// Goes on with the leg it has while the target, the tactic and its number are the same, so that a fight is one leg a tactic and not one a tick.
    /// </summary>
    private static void Engage(Unit unit, long tick, Target enemy, Cycle cycle)
    {
        if (!unit.IsAt(LegKind.Engage, enemy.Number, cycle.Flown, cycle.RangePercent))
        {
            unit.Begin(LegKind.Engage, tick, enemy.Number, unit.Motion.At, flown: cycle.Flown, rangePercent: cycle.RangePercent);
        }
    }

    /// <summary>
    /// A bot whose tactic is retreat (fighter programs spec, Decision 18). In the field it flies for its dock, and goes on with that leg while
    /// the enemy it shoots at on the way is the same. Aboard, its program is off from now on.
    /// <para>
    /// Where no swarm flies a flight is planned whole and nobody is asked on the way, so there it is an ordinary flight home that ends in
    /// the same way, with nobody to shoot at.
    /// </para>
    /// </summary>
    private void Retreat(Bot bot, long tick, Cycle cycle)
    {
        bot.Retreats = true;
        bot.RetreatsBy = cycle.FlownBy;
        if (bot.At == 0)
        {
            bot.Stayed = RunNoteKind.KeptByRetreat;
            bot.IsOff = true;
            StayAboard(bot, tick);
            return;
        }

        if (_rules.Swarm is null)
        {
            bot.Target = null;
        }

        if (bot.Target is { } target)
        {
            TraceTarget(bot, tick, target, cycle);
        }
        else
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Retreated, Flown: cycle.Flown, FlownBy: cycle.FlownBy));
        }

        EndNoMatch(bot, tick);
        EndHeld(bot);
        if (_rules.Swarm is null)
        {
            Fly(bot, tick, 0, bot.Home);
        }
        else if (!bot.IsAt(LegKind.Retreat, EnemyOf(bot) ?? 0, null))
        {
            bot.Begin(LegKind.Retreat, tick, EnemyOf(bot) ?? 0, bot.Home);
        }
    }

    /// <summary>
    /// A bot aboard with its program off: it puts down what it brought and stands there to the end, whatever its program would say. It is no
    /// longer one that could fetch anything (<see cref="Bot.CanCarry"/>), or a craft would wait for it over scrap it will never go for.
    /// </summary>
    private void StayAboard(Bot bot, long tick)
    {
        _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.SwitchedOff, Flown: Maneuver.Retreat, FlownBy: bot.RetreatsBy));
        EndNoMatch(bot, tick);
        bot.Target = null;
        if (bot.Cargo > 0)
        {
            Unload(bot, tick);
        }
        else
        {
            Idle(bot, tick);
        }
    }

    /// <summary>
    /// The other crew's fliers a unit may target, by their number: a drone's place in the swarm and a bot's in the crew, from
    /// 1. A bot reads how much a drone can still take and a drone how much a bot can: neither is told what of it is broken. Each reads of the
    /// other whom it aims at.
    /// </summary>
    private List<TargetCandidate> Enemies(Unit unit, TargetKindId kind)
    {
        var others = OthersOf(unit);
        var locks = Locks(unit, kind, others.Count);
        var own = 1;
        while (CrewOf(unit)[own - 1] != unit)
        {
            own++;
        }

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
                }, AimsAt(other, own)));
            }
        }

        return candidates;
    }

    /// <summary>
    /// Whom a flier aims at, as one of the other crew reads it (fighter programs spec, Decision 8): it, by its number
    /// <paramref name="reader"/>, a friend of its, or nobody. The bots decide first in a tick, so a bot reads whom a drone turned to on the
    /// tick before and a drone whom a bot has turned to on this one. One that aims at a flier no longer there aims at nobody.
    /// </summary>
    private IReadOnlyDictionary<string, string> AimsAt(Unit other, int reader) =>
        EnemyOf(other) is not { } at || OthersOf(other)[at - 1].IsDown ? AimsAtNobody : at == reader ? AimsAtThis : AimsAtFriend;

    private static readonly IReadOnlyDictionary<string, string> AimsAtThis = Aiming(SwarmRules.AimsAtThis);
    private static readonly IReadOnlyDictionary<string, string> AimsAtFriend = Aiming(SwarmRules.AimsAtFriend);
    private static readonly IReadOnlyDictionary<string, string> AimsAtNobody = Aiming(SwarmRules.AimsAtNobody);

    private static IReadOnlyDictionary<string, string> Aiming(string at) => new Dictionary<string, string> { [SwarmRules.AimsProperty] = at };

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
    /// At its target by its tactic, round the ship, to where it is bound, or to a stand: a flier left with nothing to do in the middle of a fight still
    /// has its velocity, and brakes by making for wherever it is.
    /// </summary>
    private Flier Next(Unit unit, SwarmRules swarm)
    {
        // Only these fly. A bot kept aboard for want of thrust has an acceleration Steering refuses, and it never begins one.
        if (unit.Doing is not (LegKind.Engage or LegKind.Patrol or LegKind.Fly or LegKind.Hover or LegKind.Retreat))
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
        return unit.Flown switch
        {
            Maneuver.HeadOn => Steering.HeadOn(unit.Motion, enemy.At, enemy.Velocity, unit.Range, unit.Acceleration, topSpeed),
            Maneuver.Circle => Steering.Circle(unit.Motion, enemy.At, enemy.Velocity, unit.Range, unit.Acceleration, topSpeed),
            Maneuver.BreakDistance => Steering.Away(unit.Motion, enemy.At, unit.Acceleration, topSpeed),
            _ => throw new InvalidOperationException($"A fight is not flown by {unit.Flown}."),
        };
    }

    /// <summary>One drone of the swarm, home where it was grown, which is where its circle round the ship begins.</summary>
    private sealed class Drone(FacilityProgram program, FieldPoint home, DroneDefinition definition) : Unit(program, home, steered: true)
    {
        public override long Acceleration => definition.Acceleration;

        private long _left = definition.Strength;

        public override WeaponPart Weapon => definition.Weapon;

        public override long Strength => _left;

        /// <summary>
        /// The share of its strength that is left, rounded down as a bot's armour is. A swarm's program asks how hurt its drone is by the word
        /// a bot's does (fighter programs spec, Decision 12), and one that read 0 would be hurt from its first tick.
        /// </summary>
        public override int ArmourPercent => (int)(_left * 100 / definition.Strength);

        public void Take(long damage) => _left = Math.Max(0, _left - damage);
    }
}
