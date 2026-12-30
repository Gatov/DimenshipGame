using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Trips;

/// <summary>Who flies in a trip, and what a program run for one of them asks and sets.</summary>
internal sealed partial class FieldTrip
{
    /// <summary>What a flier is after: a kind of target and the number of one of them, as the picker of its crew numbers them.</summary>
    private readonly record struct Target(TargetKindId Kind, int Number);

    /// <summary>Whoever flies in a trip by a program of its own, and the legs it has flown from its home.</summary>
    /// <remarks>
    /// One that is <c>steered</c> moves a tick at a time (<see cref="Move"/>), keeps the velocity it has from one leg to the
    /// next, and keeps where it was at every tick, since no leg says it. Any other is at rest whenever it is asked, and its
    /// flights are planned whole.
    /// </remarks>
    private abstract class Unit(FacilityProgram program, FieldPoint home, bool steered)
    {
        private readonly List<BotLeg> _legs = new();
        private readonly List<Flier> _path = steered ? new() { Flier.AtRest(home) } : new();

        /// <summary>The leg under way, its end and its cargo after not known until it ends; null between two.</summary>
        private BotLeg? _open;

        public FacilityProgram Program { get; } = program;

        /// <summary>Where it starts and goes home to.</summary>
        public FieldPoint Home { get; } = home;

        public IReadOnlyList<BotLeg> Legs => _legs;

        /// <summary>Where a steered one was as each tick began, from the first; nothing for any other.</summary>
        public IReadOnlyList<Flier> Path => _path;

        /// <summary>What its thruster gives it, in millimetres per tick per tick.</summary>
        public abstract long Acceleration { get; }

        /// <summary>What it fires, or null for a bot whose tool is none.</summary>
        public abstract WeaponPart? Weapon { get; }

        /// <summary>
        /// The range it circles a target at, or flies head on to: its weapon's best, or the share of it its program says. Rounded down, and held to
        /// what <see cref="Steering"/> can fly, or a share of the shortest or the longest range content allows would stop the launch.
        /// </summary>
        public long Range => Math.Clamp((Weapon?.BestRange ?? 0) * (RangePercent ?? 100) / 100, 1, FieldRules.LongestDistance);

        /// <summary>The share of its weapon's best range it holds in the fight it is in, or null where its program says none.</summary>
        public int? RangePercent => _open?.RangePercent;

        /// <summary>The first tick its weapon may fire again.</summary>
        public long ReloadedAt { get; set; }

        /// <summary>The first tick it was down, or null while it flies.</summary>
        public long? DownAt { get; private set; }

        public bool IsDown => DownAt is not null;

        /// <summary>
        /// The rock it is at, gone or not, 0 at its home, or <see cref="BotLeg.OpenSpace"/> from the moment it engages, retreats or
        /// patrols. In flight, the one it left.
        /// </summary>
        public int At { get; private set; }

        /// <summary>
        /// The heap of scrap it is at, gone or not, by its drone's number, or 0. In flight, the one it left. Apart from <see cref="At"/>,
        /// which is then <see cref="BotLeg.OpenSpace"/>: the scrap of drone 1 and rock 1 have one number.
        /// </summary>
        public int AtHeap { get; private set; }

        /// <summary>Where it is and how it goes. In a flight planned from rest to rest, where it set off from.</summary>
        public Flier Motion { get; private set; } = Flier.AtRest(home);

        /// <summary>Where it is, or in flight where it is to stand.</summary>
        public FieldPoint Heading => _open is { Kind: LegKind.Fly or LegKind.Retreat } flight ? flight.To : Motion.At;

        public LegKind? Doing => _open?.Kind;

        /// <summary>How it flies the fight it is in, or null outside one.</summary>
        public Maneuver? Flown => _open?.Flown;

        /// <summary>
        /// Whether it decides this tick: it has nothing in hand, is engaged, patrols or retreats. What a flier is engaged with changes every
        /// tick, and a program that ran when the fight began and not again could never break off, nor one that ran as a retreat began call it off.
        /// </summary>
        public bool IsFree => Doing is null or LegKind.Docked or LegKind.Hover or LegKind.Engage or LegKind.Patrol or LegKind.Retreat;

        /// <summary>Whether it has this in hand already: an engagement of this enemy flown this way, or a retreat with this enemy, 0 for none.</summary>
        public bool IsAt(LegKind kind, int enemy, Maneuver? flown, int? rangePercent = null) =>
            _open is { } leg && leg.Kind == kind && leg.Rock == enemy && leg.Flown == flown && leg.RangePercent == rangePercent;

        public long Cargo { get; set; }

        /// <summary>What it carried as the leg under way began.</summary>
        public long CargoBefore => _open?.CargoBefore ?? Cargo;

        public Target? Target { get; set; }

        /// <summary>
        /// The last target a <c>drop target</c> let go, until a pick or a way home takes its place: why a bot has none may be the doing of a
        /// tick long past, and nothing that is there now says it. Kept while the trip is traced.
        /// </summary>
        public DroppedTarget? Dropped { get; set; }

        /// <summary>How full of cargo it is, in percent, which is what a program asks. One with no hold is never full.</summary>
        public virtual int CargoPercentFull => 0;

        /// <summary>What is left of its armour, in percent, and of a drone, which has no armour apart, of all it can take.</summary>
        public virtual int ArmourPercent => 0;

        /// <summary>Whether its gun is no use to it. A drone's works for as long as the drone does.</summary>
        public virtual bool CannotFire => false;

        /// <summary>The damage it can still take until it is down, which is what the other crew's program calls its strength.</summary>
        public abstract long Strength { get; }

        /// <summary>
        /// Takes something in hand. A cut, a fight and a steered flight are given no ticks, since what ends them is not known
        /// as they begin.
        /// </summary>
        public void Begin(LegKind kind, long tick, int rock, FieldPoint to, long ticks = 0, bool isScrap = false, Maneuver? flown = null, int? rangePercent = null)
        {
            End(tick);
            _open = new BotLeg(kind, tick, tick + ticks, rock, Motion.At, to, Cargo, Cargo, isScrap, flown, rangePercent);
            if (kind is LegKind.Engage or LegKind.Patrol or LegKind.Down or LegKind.Retreat)
            {
                At = BotLeg.OpenSpace;
                AtHeap = 0;
            }
        }

        /// <summary>One tick more with nothing in hand.</summary>
        public void Stand(long tick)
        {
            if (Doing is LegKind.Engage or LegKind.Patrol or LegKind.Retreat)
            {
                End(tick);
            }

            if (_open is null)
            {
                Begin(At == 0 ? LegKind.Docked : LegKind.Hover, tick, AtHeap > 0 ? AtHeap : At, Motion.At, isScrap: AtHeap > 0);
            }
        }

        /// <summary>Whether a flight or an unload ends with the tick before this one: a steered flight, once it is there and at rest.</summary>
        public bool IsDoneAt(long tick) => _open switch
        {
            { Kind: LegKind.Fly or LegKind.Retreat } leg when steered => Motion.IsAtRestAt(leg.To),
            { Kind: LegKind.Fly or LegKind.Unload } leg => leg.End == tick,
            _ => false,
        };

        /// <summary>
        /// Down from this tick on, for good, where it has got to: at rest, empty, and after nobody. Its last tick's flight stands,
        /// so its path is changed in how it went and not in where it was.
        /// </summary>
        public void Fall(long tick)
        {
            End(tick);
            DownAt = tick;
            Cargo = 0;
            Target = null;
            Motion = Flier.AtRest(Motion.At);
            _path[^1] = Motion;
            Begin(LegKind.Down, tick, BotLeg.OpenSpace, Motion.At);
        }

        /// <summary>A tick of a steered one, wherever it takes it.</summary>
        public void Move(Flier next)
        {
            Motion = next;
            _path.Add(next);
        }

        /// <summary>
        /// Ends the leg under way, if any. One that lasted no tick was never flown. A steered flier is wherever it has got to
        /// and goes on as it was going, and any other stands where the leg led.
        /// </summary>
        public void End(long tick)
        {
            if (_open is not { } leg)
            {
                return;
            }

            if (!steered)
            {
                Motion = Flier.AtRest(leg.To);
            }

            if (tick > leg.Start)
            {
                _legs.Add(leg with { End = tick, To = Motion.At, CargoAfter = Cargo });
            }

            At = leg.Kind switch
            {
                LegKind.Retreat when Motion.IsAtRestAt(leg.To) => 0,
                LegKind.Engage or LegKind.Patrol or LegKind.Down or LegKind.Retreat => BotLeg.OpenSpace,
                _ => leg.IsScrap ? BotLeg.OpenSpace : leg.Rock,
            };
            AtHeap = leg.IsScrap ? leg.Rock : 0;
            _open = null;
        }
    }

    /// <summary>One bot of the crew, and what the report will say of it.</summary>
    private sealed class Bot(int bay, FacilityProgram program, BotReading reading, BotDamage damage, FieldRules rules)
        : Unit(program, FieldRun.Dock(bay), steered: rules.Swarm is not null)
    {
        public int Bay { get; } = bay;

        /// <summary>What it can do, by the build it flew with.</summary>
        public BotReading Reading { get; } = reading;

        /// <summary>What keeps it from working the field, so that it stays aboard, or none.</summary>
        public BotLack Lack { get; } = reading.Lack(rules);

        public override long Acceleration => Reading.Acceleration;

        public override WeaponPart? Weapon => Reading.Weapon;

        public override int CargoPercentFull => Reading.Hold > 0 ? (int)(Cargo * 100 / Reading.Hold) : 0;

        /// <summary>What the fight has broken of it.</summary>
        public BotDamage Damage { get; } = damage;

        /// <summary>What it cuts in a tick: nothing once its tool is broken.</summary>
        public long CutsPerTick => Damage.ToolIsBroken ? 0 : Reading.CutsPerTick;

        /// <summary>Whether it still flies, with its program on, can do its work and has room to bring anything home in.</summary>
        public bool CanCarry => !IsDown && !IsOff && Lack == BotLack.None && Reading.Hold > 0;

        /// <summary>The same with a whole tool to take it with. A rock is no target for one that cannot, which would stand at it taking nothing.</summary>
        public bool CanCut => CanCarry && CutsPerTick > 0;

        public override int ArmourPercent => Damage.ArmourPercent;

        public override bool CannotFire => Damage.CannotFire;

        public override long Strength => Damage.Strength;

        /// <summary>Whether it is cutting and has taken anything in this cut.</summary>
        public bool HasCut => Doing == LegKind.Cut && Cargo > CargoBefore;

        public bool EverLeft { get; set; }

        /// <summary>
        /// Whether the last run of its program said retreat, so that its program is off once it is aboard (fighter programs spec, Decision 18). Kept
        /// from the deciding to the docking, since only then is it known to have got there.
        /// </summary>
        public bool Retreats { get; set; }

        /// <summary>The action that said so, while the trip is traced.</summary>
        public string? RetreatsBy { get; set; }

        /// <summary>
        /// Whether it is aboard for good: it retreated, and nothing runs its program again. Apart from <see cref="Retreats"/>, which a later run
        /// may take back, because this one nothing does.
        /// </summary>
        public bool IsOff { get; set; }

        /// <summary>
        /// Why it stood still with no target, the last time it did before the recall: what the report says of a bot that
        /// never left.
        /// </summary>
        public RunNoteKind Stayed { get; set; } = RunNoteKind.NeverLeft;

        /// <summary>The ticks it has stood loaded since it last set off for home, from when, and where first.</summary>
        public long HeldTicks { get; set; }

        public long HeldSince { get; set; }

        public int HeldAt { get; set; }

        public long? NoMatchStart { get; set; }

        public int NoMatchAt { get; set; }
    }

    /// <summary>
    /// A flier's cycle (named rules spec, Decision 5): its facts, read as the actions above left them, and what those
    /// actions set. <c>return to craft</c> sets the bot going home and drops its target, so a target line below it picks
    /// again and overwrites the return. A target line while a target is held changes nothing: the target holds until its
    /// rock is gone or a return drops it, since choosing again each tick would turn an unconditional
    /// <c>target = rock / sort by distance high first</c> into a bot flying between the ends of the field, the farthest
    /// rock flipping on each arrival, and landing nothing. A pick that finds nothing sets no target and leaves going home
    /// as it was. <see cref="ReachedTarget"/> says a target line was reached: read only when the cycle ends with no target
    /// and not going home, it means a pick found nothing, which the report names.
    /// A bot program cannot name a need, a stock or a storage's fill.
    /// <para>
    /// Watched, it keeps the path of the action that set the bot's course (trip simulation spec, Decision 16), which a later
    /// one that sets another takes the place of: a return that of the pick above it, and a pick that of the return above it. So
    /// what is left at the end of the cycle is the action that decided, not the last one reached.
    /// </para>
    /// <para>
    /// A tactic is set apart from the course, so neither a pick nor a return takes it away, and a cycle begins with none: one kept from
    /// the tick before would be a reason that is nowhere in the program (fighter programs spec, Decision 17).
    /// </para>
    /// </summary>
    private sealed class Cycle(FieldTrip trip, Unit unit) : IProgramCycle, IRunWatch
    {
        /// <summary>Where the action in hand stands, while the run is watched.</summary>
        private string? _reaching;

        public bool GoHome { get; private set; }

        public bool ReachedTarget { get; private set; }

        /// <summary>
        /// The action that set the course the cycle ends on: the <c>return to craft</c> of a bot going home, or the <c>target</c> that
        /// chose the target it has, with its working. Null for a target held from before.
        /// </summary>
        public string? SetBy { get; private set; }

        /// <summary>How the unit flies at an enemy until its next cycle: by the last tactic set, or head on.</summary>
        public Maneuver Flown { get; private set; } = Maneuver.HeadOn;

        /// <summary>The share of the best range it is flown at, or null where the tactic was set with none.</summary>
        public int? RangePercent { get; private set; }

        /// <summary>The action that set it, or null while none has.</summary>
        public string? FlownBy { get; private set; }

        public Weighing? Picked { get; private set; }

        /// <summary>The last <c>target</c> action that found nothing, and its working.</summary>
        public string? NothingBy { get; private set; }

        public Weighing? Nothing { get; private set; }

        /// <summary>Whether a <c>drop target</c> is why the cycle ends with no target, and no pick below it was reached.</summary>
        public bool LetGo { get; private set; }

        public void Reaching(string path) => _reaching = path;

        public int StoragePercentFull => 0;

        public int CargoPercentFull => unit.CargoPercentFull;

        public int ArmourPercent => unit.ArmourPercent;

        public long? TargetDistance => unit.Target is { } target ? unit.Motion.At.DistanceTo(trip.PlaceOf(unit, target)) : null;

        /// <summary>Over what a <c>target</c> line of the kind could take, so that one is never told there is one it then cannot pick.</summary>
        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where) => TargetPicker.Any(where, trip.Candidates(unit, kind));

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case ReturnToCraft:
                    GoHome = true;
                    unit.Target = null;
                    SetBy = _reaching;
                    Picked = null;
                    break;
                case SetTarget target:
                    ReachedTarget = true;
                    LetGo = false;
                    if (unit.Target is not null)
                    {
                        break;
                    }

                    if (trip.Choose(unit, target, out var weighed) is { } picked)
                    {
                        unit.Target = picked;
                        GoHome = false;
                        SetBy = _reaching;
                        Picked = weighed;
                    }
                    else
                    {
                        NothingBy = _reaching;
                        Nothing = weighed;
                    }

                    break;
                case DropTarget:
                    Drop();
                    break;
                case SetTactics tactics:
                    Flown = trip.ManeuverOf(tactics.Tactic);
                    RangePercent = tactics.RangePercent;
                    FlownBy = _reaching;
                    break;
                default:
                    throw new InvalidOperationException($"A {action.GetType().Name} is no action of a bot.");
            }
        }

        /// <summary>
        /// The target is let go, whether this cycle picked it or an earlier one, and with it all a target line above came to: a pick below
        /// sets the course afresh, and with none the flier has no target by this action and not for want of one.
        /// </summary>
        private void Drop()
        {
            if (unit.Target is not { } target)
            {
                return;
            }

            unit.Target = null;
            unit.Dropped = _reaching is { } by ? new DroppedTarget(target.Kind, target.Number, by) : null;
            LetGo = true;
            ReachedTarget = false;
            SetBy = null;
            Picked = null;
        }

        public bool Holds(Fact fact) => fact switch
        {
            Fact.HasNoTarget => unit.Target is null,
            Fact.CarriesCargo => unit.Cargo > 0,
            Fact.AtCraft => unit.At == 0,
            Fact.CannotFire => unit.CannotFire,
            _ => false,
        };

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public bool? StockCovers(ItemId item, int runs) => false;
    }
}
