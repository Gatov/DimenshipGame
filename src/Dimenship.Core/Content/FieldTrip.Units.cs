using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>Who flies in a trip, and what a program run for one of them asks and sets.</summary>
internal sealed partial class FieldTrip
{
    /// <summary>What a flier is after: a kind of target and the number of one of them, as the picker of its crew numbers them.</summary>
    private readonly record struct Target(TargetKindId Kind, int Number);

    /// <summary>Whoever flies in a trip by a program of its own, and the legs it has flown from its home.</summary>
    private abstract class Unit(FacilityProgram program, FieldPoint home)
    {
        private readonly List<BotLeg> _legs = new();

        /// <summary>The leg under way, its end and its cargo after not known until it ends; null between two.</summary>
        private BotLeg? _open;

        public FacilityProgram Program { get; } = program;

        /// <summary>Where it starts and goes home to.</summary>
        public FieldPoint Home { get; } = home;

        public IReadOnlyList<BotLeg> Legs => _legs;

        /// <summary>The rock it is at, gone or not, or 0 at its home. In flight, the one it left.</summary>
        public int At { get; private set; }

        /// <summary>Where it is and how it goes. In a flight planned from rest to rest, where it set off from.</summary>
        public Flier Motion { get; private set; } = Flier.AtRest(home);

        /// <summary>Where it stands, or in flight where it is to stand.</summary>
        public FieldPoint Heading => _open?.To ?? Motion.At;

        public LegKind? Doing => _open?.Kind;

        /// <summary>Whether it has nothing in hand, and so decides.</summary>
        public bool IsFree => Doing is null or LegKind.Docked or LegKind.Hover;

        public long Cargo { get; set; }

        /// <summary>What it carried as the leg under way began.</summary>
        public long CargoBefore => _open?.CargoBefore ?? Cargo;

        public Target? Target { get; set; }

        /// <summary>How full of cargo it is, in percent, which is what a program asks. One with no hold is never full.</summary>
        public virtual int CargoPercentFull => 0;

        /// <summary>Takes something in hand. A cut is given no ticks, since what ends it is not known as it begins.</summary>
        public void Begin(LegKind kind, long tick, int rock, FieldPoint to, long ticks = 0)
        {
            End(tick);
            _open = new BotLeg(kind, tick, tick + ticks, rock, Motion.At, to, Cargo, Cargo);
        }

        /// <summary>One tick more with nothing in hand.</summary>
        public void Stand(long tick)
        {
            if (_open is null)
            {
                Begin(At == 0 ? LegKind.Docked : LegKind.Hover, tick, At, Motion.At);
            }
        }

        public bool IsDoneAt(long tick) => _open is { Kind: LegKind.Fly or LegKind.Unload } leg && leg.End == tick;

        /// <summary>Ends the leg under way, if any, and stands where it led. One that lasted no tick was never flown.</summary>
        public void End(long tick)
        {
            if (_open is not { } leg)
            {
                return;
            }

            if (tick > leg.Start)
            {
                _legs.Add(leg with { End = tick, CargoAfter = Cargo });
            }

            At = leg.Rock;
            Motion = Flier.AtRest(leg.To);
            _open = null;
        }
    }

    /// <summary>One bot of the crew, and what the report will say of it.</summary>
    private sealed class Bot(int bay, FacilityProgram program, BotReading reading) : Unit(program, FieldRun.Dock(bay))
    {
        public int Bay { get; } = bay;

        /// <summary>What it can do, by the build it flew with.</summary>
        public BotReading Reading { get; } = reading;

        /// <summary>What keeps it from working the field, so that it stays aboard, or none.</summary>
        public BotLack Lack { get; } = reading.Lack(atField: true);

        public override int CargoPercentFull => Reading.Hold > 0 ? (int)(Cargo * 100 / Reading.Hold) : 0;

        /// <summary>Whether it is cutting and has taken anything in this cut.</summary>
        public bool HasCut => Doing == LegKind.Cut && Cargo > CargoBefore;

        public bool EverLeft { get; set; }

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
    /// Watched, it keeps beside each thing set the path of the action that set it (trip simulation spec, Decision 16),
    /// and drops it when a later action overwrites what was set: a return forgets the pick above it, and a pick the
    /// return above it. So what is left at the end of the cycle is the action that decided, not the last one reached.
    /// </para>
    /// </summary>
    private sealed class Cycle(FieldTrip trip, Unit unit) : IProgramCycle, IRunWatch
    {
        /// <summary>Where the action in hand stands, while the run is watched.</summary>
        private string? _reaching;

        public bool GoHome { get; private set; }

        public bool ReachedTarget { get; private set; }

        /// <summary>The <c>return to craft</c> that set the bot going home, unless a pick below it overwrote that.</summary>
        public string? ReturnedBy { get; private set; }

        /// <summary>The <c>target</c> action that chose the target the cycle ends with, and its working; null for a target held from before.</summary>
        public string? PickedBy { get; private set; }

        public Weighing? Picked { get; private set; }

        /// <summary>The last <c>target</c> action that found nothing, and its working.</summary>
        public string? NothingBy { get; private set; }

        public Weighing? Nothing { get; private set; }

        public void Reaching(string path) => _reaching = path;

        public int StoragePercentFull => 0;

        public int CargoPercentFull => unit.CargoPercentFull;

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case ReturnToCraft:
                    GoHome = true;
                    unit.Target = null;
                    ReturnedBy = _reaching;
                    PickedBy = null;
                    Picked = null;
                    break;
                case SetTarget target:
                    ReachedTarget = true;
                    if (unit.Target is not null)
                    {
                        break;
                    }

                    if (trip.Choose(unit, target, out var weighed) is { } picked)
                    {
                        unit.Target = picked;
                        GoHome = false;
                        PickedBy = _reaching;
                        Picked = weighed;
                        ReturnedBy = null;
                    }
                    else
                    {
                        NothingBy = _reaching;
                        Nothing = weighed;
                    }

                    break;
                default:
                    throw new InvalidOperationException($"A {action.GetType().Name} is no action of a bot.");
            }
        }

        public bool Holds(Fact fact) => fact switch
        {
            Fact.HasNoTarget => unit.Target is null,
            Fact.CarriesCargo => unit.Cargo > 0,
            Fact.AtCraft => unit.At == 0,
            _ => false,
        };

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public bool? StockCovers(ItemId item, int runs) => false;
    }
}
