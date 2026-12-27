using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// The working state of one trip while <see cref="FieldRun.Of"/> works it out, and the rules it is flown by. Made for one
/// run and thrown away with it.
/// <para>
/// Each tick, in this order. The craft recalls its bots, for good, once what is landed and carried fills the hold, no
/// rock has anything left, or the work limit is reached; a cut under way ends there. Then every bot with nothing in hand
/// decides, in bay order, seeing the targets set before it this tick: a target whose rock is gone is dropped, a recalled
/// bot goes home, and any other runs its program once. If then every bot is docked, empty and has nothing in hand, the
/// trip is over. Otherwise the cuts take their tick, in bay order, and flights and unloads that have run their time end.
/// </para>
/// <para>
/// A flight, once begun, is finished: a bot whose rock was cut out meanwhile arrives, finds it gone and chooses again from
/// there. A cut ends when the bot is full, the rock is gone or the hold is spoken for, and what a bot leaves of a rock
/// stays for either to come back to. No tick takes more than the hold has room for beside everything landed and carried,
/// so what is cut always fits, and a trip ends whatever the programs say: from the recall on none of them is run.
/// </para>
/// <para>
/// A bot that cannot work a field stands at its dock and decides nothing. It is kept in the crew, and not left out and put
/// back after, so that its bay, its place and its one leg are any docked bot's and nothing that reads a run asks which it is.
/// </para>
/// <para>
/// Flown for a <see cref="FieldTrace"/>, each branch <see cref="Decide"/> leaves by writes its cause into the recorder
/// (trip simulation spec, Decision 16), and a pick asks <see cref="TargetPicker.Weigh"/> and takes what it chose. Nothing
/// else differs: no rule reads the recorder, and with none nothing is written, weighed or told a path.
/// </para>
/// </summary>
internal sealed class FieldTrip
{
    /// <summary>How far a bot at one rock keeps from the centre of another: the largest rock's half, and half a bot.</summary>
    private const long RockClearance = 18_000;

    private static readonly IReadOnlyDictionary<string, string> NoTags = new Dictionary<string, string>();

    private readonly FieldRules _rules;
    private readonly IReadOnlyList<FieldRock> _rocks;
    private readonly long _hold;
    private readonly Bot[] _bots;

    // By rock number, from 1; the place at 0 is not used.
    private readonly long[] _left;
    private readonly int[] _lastCutBy;
    private readonly bool[] _targeted;

    private readonly List<(long Tick, RunNote Note)> _notes = new();
    private readonly TraceRecorder? _trace;
    private long _landed;

    /// <summary>Everything landed and carried, which only grows.</summary>
    private long _spokenFor;
    private Recall _recall;

    public FieldTrip(
        FieldRules rules, IReadOnlyList<FieldRock> rocks, long hold, IReadOnlyList<CrewMember> crew, IReadOnlyList<int> bays,
        IReadOnlyList<BotReading> readings, TraceRecorder? trace = null)
    {
        _trace = trace;
        _trace?.Begin(crew.Count);
        _rules = rules;
        _rocks = rocks;
        _hold = hold;
        _bots = crew.Select((member, i) => new Bot(bays[i], member.Program, readings[i])).ToArray();
        _left = rocks.Select(r => r.Load).Prepend(0).ToArray();
        _lastCutBy = new int[_left.Length];
        _targeted = new bool[_left.Length];
    }

    private enum Recall
    {
        None,
        HoldFull,
        Cleared,
        WorkLimit,
    }

    public FieldRun Fly(ItemId item)
    {
        for (var tick = 0L; ; tick++)
        {
            if (_recall == Recall.None && RecallAt(tick) is var recall and not Recall.None)
            {
                _recall = recall;
                foreach (var bot in _bots.Where(b => b.Doing == LegKind.Cut))
                {
                    EndCut(bot, tick);
                }
            }

            foreach (var bot in _bots)
            {
                if (bot.IsFree)
                {
                    Decide(bot, tick);
                }
            }

            if (_bots.All(b => b.IsFree && b.At == 0 && b.Cargo == 0))
            {
                return Finish(tick, item);
            }

            Cut(tick);
            Arrive(tick);
        }
    }

    private Recall RecallAt(long tick) =>
        _spokenFor >= _hold ? Recall.HoldFull
        : Array.TrueForAll(_left, l => l == 0) ? Recall.Cleared
        : tick >= _rules.WorkLimit ? Recall.WorkLimit
        : Recall.None;

    private void Decide(Bot bot, long tick)
    {
        if (bot.Lack != BotLack.None)
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.CannotWork, Lack: bot.Lack));
            Idle(bot, tick);
            return;
        }

        if (bot.Target is { } held && _left[held] == 0)
        {
            bot.Target = null;
        }

        // A recall comes first and overrides the program (named rules spec, Decision 6): no rule runs, so none picks a
        // rock the bot will never fly to and marks it targeted, which the short trip's list would then leave out.
        var cycle = new BotCycle(this, bot);
        if (_recall == Recall.None)
        {
            RuleRunner.Run(bot.Program, cycle, _trace is null ? null : cycle);
            if (bot.Target is { } picked)
            {
                _targeted[picked] = true;
            }
        }

        if (_recall != Recall.None)
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Recalled, Recall: Cause(_recall)));
            GoHome(bot, tick);
        }
        else if (cycle.GoHome)
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Returned, Action: cycle.ReturnedBy));
            GoHome(bot, tick);
        }
        else if (bot.Target is { } rock)
        {
            if (cycle.PickedBy is { } action)
            {
                bot.PickedAt = _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Picked, rock, action, cycle.Picked)) ?? tick;
            }
            else
            {
                _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Kept, rock, PickedAt: bot.PickedAt));
            }

            EndNoMatch(bot, tick);
            if (bot.At != rock)
            {
                Fly(bot, tick, rock, PlaceAt(rock, bot));
            }
            else if (bot.Cargo < bot.Reading.Hold)
            {
                bot.Begin(LegKind.Cut, tick, rock, bot.Place);
            }
            else
            {
                Idle(bot, tick);
            }
        }
        else
        {
            // No target: no TARGET action was reached, or the one reached found no rock to answer it. The second is a
            // wait the report names wherever the bot is; the first matters only to a bot that never leaves.
            bot.Stayed = cycle.ReachedTarget ? RunNoteKind.NeverMatched : RunNoteKind.NeverLeft;
            if (cycle.ReachedTarget)
            {
                _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.FoundNothing, Action: cycle.NothingBy, Weighed: cycle.Nothing));
                NoMatch(bot, tick);
            }
            else
            {
                _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.NoTargetLine));
                EndNoMatch(bot, tick);
            }

            Idle(bot, tick);
        }
    }

    /// <summary>
    /// A bot's place in the crew, which is how the trace names it. Asked only as an entry is recorded: the branches of
    /// <see cref="Decide"/> record through <c>_trace?.Record</c>, and nothing else does, so a cause is what the trip did
    /// and never what a second reading of the program says it must have done, and a trip nobody traces builds no entry
    /// and finds no index.
    /// </summary>
    private int Index(Bot bot) => Array.IndexOf(_bots, bot);

    private static RecallCause Cause(Recall recall) => recall switch
    {
        Recall.HoldFull => RecallCause.HoldFull,
        Recall.Cleared => RecallCause.Cleared,
        Recall.WorkLimit => RecallCause.WorkLimit,
        _ => throw new InvalidOperationException("No recall stands."),
    };

    /// <summary>One step of the way home: the flight, then the unload, then nothing.</summary>
    private void GoHome(Bot bot, long tick)
    {
        EndNoMatch(bot, tick);
        bot.Target = null;
        if (bot.At != 0)
        {
            EndHeld(bot);
            Fly(bot, tick, 0, FieldRun.Dock(bot.Bay));
        }
        else if (bot.Cargo > 0)
        {
            EndHeld(bot);
            bot.Begin(LegKind.Unload, tick, 0, bot.Place, Math.Max(1, _rules.UnloadTicks));
        }
        else
        {
            if (_recall == Recall.None)
            {
                bot.Stayed = RunNoteKind.KeptAtCraft;
            }

            Idle(bot, tick);
        }
    }

    private static void Fly(Bot bot, long tick, int rock, FieldPoint to)
    {
        bot.EverLeft = true;
        bot.Begin(LegKind.Fly, tick, rock, to, Flight.Ticks(bot.Place.DistanceTo(to), bot.Reading.Acceleration, bot.Reading.TurnTicks));
    }

    /// <summary>
    /// The place at a rock a bot sets off for (seeded rock field spec, Decision 5): of the eight round it, the nearest to
    /// the bot that is a bot's width from where every other bot stands or is flying to, and clear of every other rock
    /// still there. Where none is that clear, the nearest that no bot has. Chosen as it sets off and kept, because a bot
    /// does not change course; so two bots stand apart without either waiting for the other.
    /// </summary>
    private FieldPoint PlaceAt(int rock, Bot bot)
    {
        var centre = _rocks[rock - 1].At;
        var along = _rules.Stand;
        var diagonal = _rules.Stand * 70_711 / 100_000;
        ReadOnlySpan<FieldPoint> places =
        [
            new(centre.X + along, centre.Y),
            new(centre.X + diagonal, centre.Y + diagonal),
            new(centre.X, centre.Y + along),
            new(centre.X - diagonal, centre.Y + diagonal),
            new(centre.X - along, centre.Y),
            new(centre.X - diagonal, centre.Y - diagonal),
            new(centre.X, centre.Y - along),
            new(centre.X + diagonal, centre.Y - diagonal),
        ];

        var others = _bots.Where(b => b != bot).Select(b => b.Heading).ToList();
        FieldPoint? clear = null;
        FieldPoint? free = null;
        foreach (var place in places)
        {
            if (IsNearer(place, free) && !others.Contains(place))
            {
                free = place;
            }

            if (IsNearer(place, clear) && others.All(o => o.DistanceTo(place) >= FieldRun.BotWidth) && IsClearOfOtherRocks(place, rock))
            {
                clear = place;
            }
        }

        // One is always free: a crew is never more than there are places.
        return clear ?? free!.Value;

        // Squared, so that of two places a fraction of a millimetre apart the nearer is taken and not the first.
        bool IsNearer(FieldPoint place, FieldPoint? than) => than is not { } best || Squared(place, bot.Place) < Squared(best, bot.Place);
    }

    private static long Squared(FieldPoint a, FieldPoint b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

    private bool IsClearOfOtherRocks(FieldPoint place, int rock)
    {
        for (var k = 1; k < _left.Length; k++)
        {
            if (k != rock && _left[k] > 0 && _rocks[k - 1].At.DistanceTo(place) < RockClearance)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The rock a TARGET action picks, or null when none is left (target picker spec, Decision 3). Each rock with anything
    /// left is a candidate numbered as the field numbers it, with its distance in the plane from where the bot is, its
    /// locks (the <b>other</b> bots targeting it, so a bot alone on a rock reads 0) and what is left of it as its load;
    /// <see cref="TargetPicker"/> does the rest. A target of another kind than the field's matches nothing, and weighs
    /// nothing. <paramref name="weighed"/> is the pick's working while a trace is asked for, and null otherwise.
    /// </summary>
    private int? Choose(Bot bot, SetTarget target, out Weighing? weighed)
    {
        weighed = null;
        if (target.Kind != _rules.Kind)
        {
            return null;
        }

        var candidates = new List<TargetCandidate>(_rocks.Count);
        for (var rock = 1; rock < _left.Length; rock++)
        {
            if (_left[rock] > 0)
            {
                candidates.Add(new TargetCandidate(rock, new Dictionary<string, long>
                {
                    [TargetProperties.Distance.Id] = bot.Place.DistanceTo(_rocks[rock - 1].At),
                    [TargetProperties.Locks.Id] = _bots.Count(o => o != bot && o.Target == rock),
                    [FieldRock.LoadProperty] = _left[rock],
                }, NoTags));
            }
        }

        if (_trace is null)
        {
            return TargetPicker.Pick(target.Stages, candidates);
        }

        weighed = TargetPicker.Weigh(target.Stages, candidates);
        return weighed.Chosen;
    }

    /// <summary>A tick of every cut, in bay order, and the end of those that are done by it.</summary>
    private void Cut(long tick)
    {
        foreach (var bot in _bots)
        {
            if (bot.Doing == LegKind.Cut)
            {
                var room = Math.Min(bot.Reading.Hold - bot.Cargo, _hold - _spokenFor);
                var taken = Math.Min(Math.Min(bot.Reading.CutsPerTick, room), _left[bot.At]);
                bot.Cargo += taken;
                _left[bot.At] -= taken;
                _spokenFor += taken;
            }
        }

        // Before any cut ends, so that every bot at the rock is still there to be counted.
        for (var rock = 1; rock < _left.Length; rock++)
        {
            if (_left[rock] == 0)
            {
                NoteSplit(rock, tick);
            }
        }

        foreach (var bot in _bots)
        {
            if (bot.Doing == LegKind.Cut && (bot.Cargo >= bot.Reading.Hold || _left[bot.At] == 0 || _spokenFor >= _hold))
            {
                EndCut(bot, tick + 1);
            }
        }
    }

    /// <summary>
    /// A cut that took nothing began on the very tick another bot took the last of the rock. That bot cut none of it, so
    /// it is said to have found it gone, as one a tick later is.
    /// </summary>
    private void EndCut(Bot bot, long tick)
    {
        if (bot.HasCut)
        {
            _lastCutBy[bot.At] = bot.Bay;
        }
        else if (_left[bot.At] == 0)
        {
            NoteFoundGone(bot, tick);
        }

        bot.End(tick);
    }

    /// <summary>
    /// A rock just gone that two or more bots had each cut some of, in the cuts they ended it with, if any of them leaves
    /// it with room to spare.
    /// </summary>
    private void NoteSplit(int rock, long tick)
    {
        var cutting = 0;
        var roomLeft = false;
        foreach (var bot in _bots)
        {
            if (Shares(bot))
            {
                cutting++;
                roomLeft |= bot.Cargo < bot.Reading.Hold;
            }
        }

        if (cutting > 1 && roomLeft)
        {
            var shares = _bots.Where(Shares).Select(b => new BotShare(b.Bay, b.Cargo - b.CargoBefore)).ToList();
            _notes.Add((tick + 1, new RunNote(RunNoteKind.Split, shares[0].Bay, rock, Shares: shares, At: tick + 1)));
        }

        bool Shares(Bot bot) => bot.HasCut && bot.At == rock;
    }

    private void NoteFoundGone(Bot bot, long tick) =>
        _notes.Add((tick, new RunNote(RunNoteKind.FoundGone, bot.Bay, bot.At, _lastCutBy[bot.At], At: tick)));

    /// <summary>
    /// The flights and unloads whose last tick this was. After the cuts have ended, so that a bot arriving on the tick its
    /// rock runs out can say who had cut it.
    /// </summary>
    private void Arrive(long tick)
    {
        foreach (var bot in _bots)
        {
            if (!bot.IsDoneAt(tick + 1))
            {
                continue;
            }

            if (bot.Doing == LegKind.Unload)
            {
                _landed += bot.Cargo;
                bot.Cargo = 0;
            }

            bot.End(tick + 1);
            if (bot.At != 0 && _left[bot.At] == 0)
            {
                NoteFoundGone(bot, tick + 1);
            }
        }
    }

    /// <summary>A tick with nothing in hand; a loaded bot's is cargo held.</summary>
    private static void Idle(Bot bot, long tick)
    {
        bot.Stand(tick);
        if (bot.Cargo > 0)
        {
            if (bot.HeldTicks++ == 0)
            {
                bot.HeldSince = tick;
                bot.HeldAt = bot.At;
            }
        }
    }

    /// <summary>
    /// A loaded bot is on its way home at last. Only the ticks it stood count: counting from the end of its cut would scold
    /// a program that goes on to a second rock, which is the one the player is meant to find.
    /// </summary>
    private void EndHeld(Bot bot)
    {
        if (bot.HeldTicks > 0)
        {
            _notes.Add((bot.HeldSince, new RunNote(RunNoteKind.HeldCargo, bot.Bay, bot.HeldAt, Ticks: bot.HeldTicks, At: bot.HeldSince)));
        }

        bot.HeldTicks = 0;
    }

    /// <summary>A bot stands from this tick with no rock to answer its TARGET action, where it is, unless it already did.</summary>
    private static void NoMatch(Bot bot, long tick)
    {
        if (bot.NoMatchStart is null)
        {
            bot.NoMatchStart = tick;
            bot.NoMatchAt = bot.At;
        }
    }

    /// <summary>
    /// The wait, if any, is over as this tick begins. One that began on it was none: the tick on which a trip is found to
    /// have ended is not a tick of the trip, and a bot home with no rock left for it would be said to have waited there.
    /// </summary>
    private void EndNoMatch(Bot bot, long tick)
    {
        if (bot.NoMatchStart is { } start && tick > start)
        {
            _notes.Add((start, new RunNote(RunNoteKind.NoRockMatched, bot.Bay, bot.NoMatchAt, Ticks: tick - start, At: start)));
        }

        bot.NoMatchStart = null;
    }

    private FieldRun Finish(long workTicks, ItemId item)
    {
        foreach (var bot in _bots)
        {
            bot.End(workTicks);
            EndNoMatch(bot, workTicks);
            if (!bot.EverLeft)
            {
                // A bot that never left says why once, by the rule that kept it, and not again as a wait at the craft.
                _notes.RemoveAll(n => n.Note.Kind == RunNoteKind.NoRockMatched && n.Note.Bay == bot.Bay);
                _notes.Add((0, bot.Lack == BotLack.None
                    ? new RunNote(bot.Stayed, bot.Bay)
                    : new RunNote(RunNoteKind.StayedAboard, bot.Bay, Lack: bot.Lack, Reading: bot.Reading)));
            }
        }

        var report = _notes.OrderBy(n => n.Tick).ThenBy(n => n.Note.Bay).Select(n => n.Note).ToList();
        if (_recall == Recall.WorkLimit)
        {
            report.Add(new RunNote(RunNoteKind.WorkLimit));
        }

        var most = Math.Min(_rocks.Sum(r => r.Load), _hold);
        if (_recall == Recall.HoldFull)
        {
            report.Add(new RunNote(RunNoteKind.HoldFull));
        }
        else if (_landed < most)
        {
            var untargeted = Enumerable.Range(1, _rocks.Count).Where(k => !_targeted[k]).ToList();
            report.Add(new RunNote(RunNoteKind.Short, Amount: most - _landed, Untargeted: untargeted));
        }

        return new FieldRun(
            workTicks, item, _landed, most, _rocks, _bots.Select(b => b.Reading).ToList(), _bots.Select(b => b.Legs).ToList(),
            _bots.Select(b => b.Bay).ToList(), report);
    }

    /// <summary>One bot's state over a trip, and the legs it has flown.</summary>
    private sealed class Bot(int bay, FacilityProgram program, BotReading reading)
    {
        private readonly List<BotLeg> _legs = new();

        /// <summary>The leg under way, its end and its cargo after not known until it ends; null between two.</summary>
        private BotLeg? _open;

        public int Bay { get; } = bay;

        public FacilityProgram Program { get; } = program;

        /// <summary>What it can do, by the build it flew with.</summary>
        public BotReading Reading { get; } = reading;

        /// <summary>What keeps it from working the field, so that it stays aboard, or none.</summary>
        public BotLack Lack { get; } = reading.Lack(atField: true);

        public IReadOnlyList<BotLeg> Legs => _legs;

        /// <summary>The rock it is at, gone or not, or 0 at the craft. In flight, the one it left.</summary>
        public int At { get; private set; }

        /// <summary>Where it stands. In flight, where it set off from.</summary>
        public FieldPoint Place { get; private set; } = FieldRun.Dock(bay);

        /// <summary>Where it stands, or in flight where it is to stand.</summary>
        public FieldPoint Heading => _open?.To ?? Place;

        public LegKind? Doing => _open?.Kind;

        /// <summary>Whether it has nothing in hand, and so decides.</summary>
        public bool IsFree => Doing is null or LegKind.Docked or LegKind.Hover;

        public long Cargo { get; set; }

        /// <summary>What it carried as the leg under way began.</summary>
        public long CargoBefore => _open?.CargoBefore ?? Cargo;

        /// <summary>Whether it is cutting and has taken anything in this cut.</summary>
        public bool HasCut => Doing == LegKind.Cut && Cargo > CargoBefore;

        public int? Target { get; set; }

        /// <summary>The tick of the trace's entry for the pick that chose its target. Written only while a trace is asked for.</summary>
        public long PickedAt { get; set; }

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

        /// <summary>Takes something in hand. A cut is given no ticks, since what ends it is not known as it begins.</summary>
        public void Begin(LegKind kind, long tick, int rock, FieldPoint to, long ticks = 0)
        {
            End(tick);
            _open = new BotLeg(kind, tick, tick + ticks, rock, Place, to, Cargo, Cargo);
        }

        /// <summary>One tick more with nothing in hand.</summary>
        public void Stand(long tick)
        {
            if (_open is null)
            {
                Begin(At == 0 ? LegKind.Docked : LegKind.Hover, tick, At, Place);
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
            Place = leg.To;
            _open = null;
        }
    }

    /// <summary>
    /// A bot's cycle (named rules spec, Decision 5): its facts, read as the actions above left them, and what those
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
    private sealed class BotCycle(FieldTrip trip, Bot bot) : IProgramCycle, IRunWatch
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

        public int CargoPercentFull => (int)(bot.Cargo * 100 / bot.Reading.Hold);

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case ReturnToCraft:
                    GoHome = true;
                    bot.Target = null;
                    ReturnedBy = _reaching;
                    PickedBy = null;
                    Picked = null;
                    break;
                case SetTarget target:
                    ReachedTarget = true;
                    if (bot.Target is not null)
                    {
                        break;
                    }

                    if (trip.Choose(bot, target, out var weighed) is { } rock)
                    {
                        bot.Target = rock;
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
            Fact.HasNoTarget => bot.Target is null,
            Fact.CarriesCargo => bot.Cargo > 0,
            Fact.AtCraft => bot.At == 0,
            _ => false,
        };

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public bool? StockCovers(ItemId item, int batches) => false;
    }
}
