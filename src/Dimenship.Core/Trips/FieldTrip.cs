using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Trips;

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
/// In a field with a swarm every flight is steered, and the tick has more steps: the drones with nothing in hand decide
/// after the bots, and after the cuts every flier of both crews is moved (<c>FieldTrip.Swarm.cs</c>). Before the cuts
/// everybody fires, and after the flights the shots land (<c>FieldTrip.Fight.cs</c>). The bots at a fallen drone's scrap load after
/// the cuts (<c>FieldTrip.Scrap.cs</c>). Such a field is cleared only when it has no drone, rock or scrap left that anybody could
/// deal with, and its hold is never full where there is nothing to fill it with. The trip is over too when
/// every bot that is not home is down, and the crew is recalled on the tick the last of those that left goes down.
/// </para>
/// <para>
/// A bot that retreated is done with the field: it stands at its dock with its program off (<see cref="Bot.IsOff"/>), which is home, empty
/// and with nothing in hand, so it holds no trip up.
/// </para>
/// <para>
/// Flown for a <see cref="FieldTrace"/>, each branch <see cref="Decide"/> leaves by writes its cause into the recorder
/// (trip simulation spec, Decision 16), and a pick asks <see cref="TargetPicker.Weigh"/> and takes what it chose. Nothing
/// else differs: no rule reads the recorder, and with none nothing is written, weighed or told a path.
/// </para>
/// </summary>
internal sealed partial class FieldTrip
{
    /// <summary>How far a bot at one rock keeps from the centre of another: the largest rock's half, and half a bot.</summary>
    private const long RockClearance = 18_000;

    private static readonly IReadOnlyDictionary<string, string> NoTags = new Dictionary<string, string>();

    private readonly FieldRules _rules;
    private readonly IReadOnlyList<FieldRock> _rocks;
    private readonly long _hold;
    private readonly Bot[] _bots;
    private readonly Drone[] _drones;

    /// <summary>Both crews, bots first.</summary>
    private readonly Unit[] _units;

    // By rock number, from 1; the place at 0 is not used.
    private readonly long[] _left;
    private readonly int[] _lastCutBy;
    private readonly bool[] _targeted;

    private readonly List<(long Tick, RunNote Note)> _notes = new();
    private readonly IReadOnlyList<TacticDefinition> _tactics;
    private readonly TraceRecorder? _trace;

    /// <summary>
    /// Everything landed and carried. It grows, and falls only by the load of a bot that is shot down. A trip ends with nobody carrying
    /// anything, so it is then what landed.
    /// </summary>
    private long _spokenFor;
    private RecallCause? _recall;

    public FieldTrip(
        FieldRules rules, IReadOnlyList<FieldRock> rocks, long hold, IReadOnlyList<CrewMember> crew, IReadOnlyList<int> bays,
        IReadOnlyList<BotReading> readings, IReadOnlyList<BotDamage> damage, IReadOnlyList<FieldPoint> drones, FacilityProgram? swarmProgram,
        IReadOnlyList<TacticDefinition> tactics, TraceRecorder? trace)
    {
        _tactics = tactics;
        _trace = trace;
        _trace?.Begin(crew.Count);
        _rules = rules;
        _rocks = rocks;
        _hold = hold;
        _bots = crew.Select((member, i) => new Bot(bays[i], member.Program, readings[i], damage[i], rules)).ToArray();
        _drones = drones.Select(home => new Drone(swarmProgram!, home, rules.Swarm!.Drone)).ToArray();
        _units = _bots.Concat<Unit>(_drones).ToArray();
        _left = rocks.Select(r => r.Load).Prepend(0).ToArray();
        _lastCutBy = new int[_left.Length];
        _targeted = new bool[_left.Length];
        _heaps = new long[drones.Count + 1];
    }

    public FieldRun Fly(ItemId item)
    {
        for (var tick = 0L; ; tick++)
        {
            if (_recall is null && RecallAt(tick) is { } recall)
            {
                _recall = recall;
                foreach (var bot in _bots)
                {
                    if (bot.Doing == LegKind.Cut)
                    {
                        EndCut(bot, tick);
                    }
                    else if (bot.Doing == LegKind.Load)
                    {
                        bot.End(tick);
                    }
                }
            }

            foreach (var bot in _bots)
            {
                if (bot.IsFree || bot.IsDown)
                {
                    Decide(bot, tick);
                }
            }

            if (Array.TrueForAll(_bots, b => b.IsDown || b.IsFree && b.At == 0 && b.Cargo == 0))
            {
                return Finish(tick, item);
            }

            foreach (var drone in _drones)
            {
                if (drone.IsFree)
                {
                    Decide(drone, tick);
                }
            }

            var fired = _shots.Count;
            Fire(tick);
            Cut(tick);
            if (_rules.Swarm is { } swarm)
            {
                Load(swarm, tick);
                Steer(swarm);
                Land(fired, tick);
            }

            Arrive(tick);
        }
    }

    private RecallCause? RecallAt(long tick) =>
        IsLost ? RecallCause.AllDown
        : _spokenFor >= _hold && (_rules.HasRocks || _hold > 0) ? (IsRoomForAll ? RecallCause.Cleared : RecallCause.HoldFull)
        : IsCleared ? RecallCause.Cleared
        : tick >= _rules.WorkLimit ? RecallCause.WorkLimit
        : null;

    /// <summary>
    /// Whether the hold is no less than all the field has, at a site with a swarm. The hold a trip is given is the room its launch kept, which
    /// there counts the scrap of the largest swarm, so taking the last of it is clearing the field and says nothing of the craft.
    /// </summary>
    private bool IsRoomForAll => _drones.Length > 0 && AllThere <= _hold;

    /// <summary>All the field has: its rocks, and the scrap of every one of its drones.</summary>
    private long AllThere => _rocks.Sum(r => r.Load) + (_rules.Swarm?.ScrapOf(_drones.Length) ?? 0);

    /// <summary>
    /// Nobody left to fight and nothing left to fetch, or nobody to fetch it. The second is asked only where there was a swarm: a
    /// mining crew that can carry nothing stays aboard, and its trip is over on its first tick.
    /// </summary>
    private bool IsCleared
    {
        get
        {
            if (_drones.Length == 0)
            {
                return Array.TrueForAll(_left, l => l == 0);
            }

            if (!Array.TrueForAll(_drones, d => d.IsDown))
            {
                return false;
            }

            var rocksAreDone = Array.TrueForAll(_left, l => l == 0) || !Array.Exists(_bots, b => b.CanCut);
            return (rocksAreDone && Array.TrueForAll(_heaps, h => h == 0)) || !Array.Exists(_bots, b => b.CanCarry);
        }
    }

    private void Decide(Bot bot, long tick)
    {
        // It is asked, and answers, only so that its trace says why it does nothing from here to the end.
        if (bot.IsDown)
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Down));
            return;
        }

        if (bot.Lack != BotLack.None)
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.CannotWork, Lack: bot.Lack));
            Idle(bot, tick);
            return;
        }

        if (bot.IsOff)
        {
            StayAboard(bot, tick);
            return;
        }

        bot.Retreats = false;
        if (bot.Target is { } held && (IsGone(held) || IsRock(held.Kind) && !bot.CanCut))
        {
            bot.Target = null;
        }

        // A recall comes first and overrides the program (named rules spec, Decision 6): no rule runs, so none picks a
        // rock the bot will never fly to and marks it targeted, which the short trip's list would then leave out.
        if (_recall is { } recalled)
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Recalled, Recall: recalled));
            GoHome(bot, tick);
            return;
        }

        var cycle = new Cycle(this, bot);
        RuleRunner.Run(bot.Program, cycle, _trace is null ? null : cycle);
        if (bot.Target is { } picked && IsRock(picked.Kind))
        {
            _targeted[picked.Number] = true;
        }

        // Before the return, which it wins over whichever stands first: a bot told both is to stay home (fighter programs spec, Decision 18).
        if (cycle.Flown == Maneuver.Retreat)
        {
            Retreat(bot, tick, cycle);
        }
        else if (cycle.GoHome)
        {
            _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.Returned, Action: cycle.SetBy));
            bot.Dropped = null;
            GoHome(bot, tick);
        }
        else if (bot.Target is { } target)
        {
            var rock = target.Number;
            var isScrap = IsScrap(target.Kind);
            TraceTarget(bot, tick, target, cycle);
            EndNoMatch(bot, tick);
            if (!isScrap && !IsRock(target.Kind))
            {
                bot.EverLeft = true;
                Engage(bot, tick, target, cycle.Flown);
            }
            else if (rock != (isScrap ? bot.AtHeap : bot.At))
            {
                var place = isScrap ? PlaceBeside(_drones[rock - 1].Motion.At, FieldRules.BotWidth, 0, bot) : PlaceBeside(_rocks[rock - 1].At, _rules.Stand, rock, bot);
                Fly(bot, tick, rock, place, isScrap);
            }
            else if (bot.Cargo < bot.Reading.Hold)
            {
                bot.Begin(isScrap ? LegKind.Load : LegKind.Cut, tick, rock, bot.Motion.At, isScrap: isScrap);
            }
            else
            {
                Idle(bot, tick);
            }
        }
        else
        {
            // No target: no TARGET action was reached, or the one reached found no rock to answer it, or a drop let go what there was. The
            // second is a wait the report names wherever the bot is; the others matter only to a bot that never leaves.
            bot.Stayed = cycle.LetGo ? RunNoteKind.DroppedEveryTarget
                : !cycle.ReachedTarget ? RunNoteKind.NeverLeft
                : _rules.Swarm is null ? RunNoteKind.NeverMatched : RunNoteKind.NeverMatchedAnything;
            if (cycle.ReachedTarget)
            {
                _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.FoundNothing, Action: cycle.NothingBy, Weighed: cycle.Nothing, Dropped: bot.Dropped));
                NoMatch(bot, tick);
            }
            else
            {
                _trace?.Record(Index(bot), new TraceEntry(tick, TraceCause.NoTargetLine, Dropped: bot.Dropped));
                EndNoMatch(bot, tick);
            }

            Idle(bot, tick);
        }
    }

    /// <summary>
    /// A bot has this target, picked by this run of its program or kept from an earlier one. A tactic is written only where one is flown, at an
    /// enemy or in a retreat: on the way to scrap the bot has it and does nothing by it.
    /// </summary>
    private void TraceTarget(Bot bot, long tick, Target target, Cycle cycle)
    {
        if (_trace is null)
        {
            return;
        }

        var flies = IsEnemy(target.Kind) || cycle.Flown == Maneuver.Retreat;
        Maneuver? flown = flies ? cycle.Flown : null;
        var by = flies ? cycle.FlownBy : null;
        if (cycle.SetBy is { } action)
        {
            _trace.Record(Index(bot), new TraceEntry(tick, TraceCause.Picked, target.Number, action, cycle.Picked, Flown: flown, FlownBy: by, Dropped: bot.Dropped));
            bot.Dropped = null;
        }
        else
        {
            _trace.Keep(Index(bot), tick, target.Number, flown, by);
        }
    }

    /// <summary>The kernel's way of flying a tactic. A program names one of the catalog's, which the loader, the commands and the save hold it to.</summary>
    private Maneuver ManeuverOf(TacticId tactic) =>
        _tactics.FirstOrDefault(t => t.Id == tactic)?.Maneuver ?? throw new InvalidOperationException($"There is no tactic '{tactic}'.");

    /// <summary>
    /// A bot's place in the crew, which is how the trace names it. Asked only as an entry is recorded: the branches of
    /// <see cref="Decide"/> record through <c>_trace?.Record</c>, and nothing else does, so a cause is what the trip did
    /// and never what a second reading of the program says it must have done, and a trip nobody traces builds no entry
    /// and finds no index.
    /// </summary>
    private int Index(Bot bot) => Array.IndexOf(_bots, bot);

    /// <summary>One step of the way home: the flight, then the unload, then nothing.</summary>
    private void GoHome(Bot bot, long tick)
    {
        EndNoMatch(bot, tick);
        bot.Target = null;
        if (bot.At != 0)
        {
            EndHeld(bot);
            Fly(bot, tick, 0, bot.Home);
        }
        else if (bot.Cargo > 0)
        {
            Unload(bot, tick);
        }
        else
        {
            if (_recall is null)
            {
                bot.Stayed = RunNoteKind.KeptAtCraft;
            }

            Idle(bot, tick);
        }
    }

    private void Unload(Bot bot, long tick)
    {
        EndHeld(bot);
        bot.Begin(LegKind.Unload, tick, 0, bot.Motion.At, Math.Max(1, _rules.UnloadTicks));
    }

    private void Fly(Bot bot, long tick, int rock, FieldPoint to, bool isScrap = false)
    {
        bot.EverLeft = true;
        var ticks = _rules.Swarm is null ? Flight.Ticks(bot.Motion.At.DistanceTo(to), bot.Reading.Acceleration, bot.Reading.TurnTicks) : 0;
        bot.Begin(LegKind.Fly, tick, rock, to, ticks, isScrap);
    }

    /// <summary>
    /// The place at a rock or a heap a bot sets off for (seeded rock field spec, Decision 5): of the eight round it, the nearest to
    /// the bot that is a bot's width from where every other bot stands or is flying to, and clear of every other rock
    /// still there (<paramref name="rock"/> is the one it goes to, 0 for a heap). Where none is that clear, the nearest that no bot has. Chosen as it sets off and kept, because a bot
    /// does not change course; so two bots stand apart without either waiting for the other.
    /// </summary>
    private FieldPoint PlaceBeside(FieldPoint centre, long along, int rock, Bot bot)
    {
        var diagonal = along * 70_711 / 100_000;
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

            if (IsNearer(place, clear) && others.All(o => o.DistanceTo(place) >= FieldRules.BotWidth) && IsClearOfOtherRocks(place, rock))
            {
                clear = place;
            }
        }

        // One is always free: a crew is never more than there are places.
        return clear ?? free!.Value;

        // Squared, so that of two places a fraction of a millimetre apart the nearer is taken and not the first.
        bool IsNearer(FieldPoint place, FieldPoint? than) => than is not { } best || Squared(place, bot.Motion.At) < Squared(best, bot.Motion.At);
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
    /// What a TARGET action picks, or null when nothing is left to pick (target picker spec, Decision 3): a rock for a bot, or
    /// where the field has a swarm a flier of the other crew or the scrap of one. <see cref="Candidates"/> says what there is and
    /// <see cref="TargetPicker"/> does the rest. <paramref name="weighed"/> is the pick's working while a trace is asked for, and null
    /// otherwise, as it is for a kind the unit can go for none of, where nothing was weighed.
    /// </summary>
    private Target? Choose(Unit unit, SetTarget target, out Weighing? weighed)
    {
        weighed = null;
        var candidates = Candidates(unit, target.Kind);
        if (_trace is null || unit is Drone || !CanGoFor(unit, target.Kind))
        {
            return Picked(TargetPicker.Pick(target.Stages, candidates));
        }

        weighed = TargetPicker.Weigh(target.Stages, candidates);
        return Picked(weighed.Chosen);

        Target? Picked(int? number) => number is { } chosen ? new Target(target.Kind, chosen) : null;
    }

    /// <summary>
    /// Whether a unit can go for things of a kind at all. The field may have none of the kind; and a rock or scrap is none for a bot with no
    /// hold, nor a rock for one whose tool is broken, which would stand at it taking nothing.
    /// </summary>
    private bool CanGoFor(Unit unit, TargetKindId kind) =>
        IsRock(kind) ? unit is Bot { CanCut: true } : IsScrap(kind) ? unit is Bot { CanCarry: true } : IsEnemy(kind);

    /// <summary>What a unit could take as its target of a kind, with all that a program may ask of each: the one list a pick and an <c>if any</c> weigh.</summary>
    private List<TargetCandidate> Candidates(Unit unit, TargetKindId kind) =>
        !CanGoFor(unit, kind) ? new List<TargetCandidate>()
        : IsRock(kind) ? LoadsLeft(unit, kind, _left, rock => _rocks[rock - 1].At)
        : IsScrap(kind) ? LoadsLeft(unit, kind, _heaps, heap => _drones[heap - 1].Motion.At)
        : Enemies(unit, kind);

    /// <summary>Where a unit's target is: a rock's place, where a drone fell, or where a flier of the other crew was as the tick began.</summary>
    private FieldPoint PlaceOf(Unit unit, Target target) =>
        IsRock(target.Kind) ? _rocks[target.Number - 1].At
        : IsScrap(target.Kind) ? _drones[target.Number - 1].Motion.At
        : OthersOf(unit)[target.Number - 1].Motion.At;

    /// <summary>
    /// Each rock, or each heap of scrap, with anything left, by its number, with its distance in the plane from where the bot is,
    /// its locks and what is left of it as its load. <paramref name="left"/> is what is left of each by its number, from 1, and
    /// <paramref name="at"/> where one lies.
    /// </summary>
    private List<TargetCandidate> LoadsLeft(Unit unit, TargetKindId kind, long[] left, Func<int, FieldPoint> at)
    {
        var locks = Locks(unit, kind, left.Length - 1);
        var candidates = new List<TargetCandidate>(left.Length - 1);
        for (var number = 1; number < left.Length; number++)
        {
            if (left[number] > 0)
            {
                candidates.Add(new TargetCandidate(number, new Dictionary<string, long>
                {
                    [TargetProperties.Distance.Id] = unit.Motion.At.DistanceTo(at(number)),
                    [TargetProperties.Locks.Id] = locks[number],
                    [FieldRock.LoadProperty] = left[number],
                }, NoTags));
            }
        }

        return candidates;
    }

    /// <summary>
    /// How many <b>others</b> of a unit's own crew are after each thing of a kind, by its number from 1, so that one alone on a
    /// target reads 0. The other crew's are not counted: its program could do nothing about them. Counted once for a pick
    /// and not for each candidate, since a flier that finds nothing asks again on every tick.
    /// </summary>
    private int[] Locks(Unit unit, TargetKindId kind, int most)
    {
        var locks = new int[most + 1];
        foreach (var other in CrewOf(unit))
        {
            if (other != unit && other.Target is { } target && target.Kind == kind)
            {
                locks[target.Number]++;
            }
        }

        return locks;
    }

    private bool IsRock(TargetKindId kind) => _rules.HasRocks && kind == _rules.Kind;

    /// <summary>Whether a bot has nothing more to do about its target: a rock or a heap that is gone, or a drone that is down.</summary>
    private bool IsGone(Target target) =>
        IsRock(target.Kind) ? _left[target.Number] == 0
        : IsScrap(target.Kind) ? _heaps[target.Number] == 0
        : _drones[target.Number - 1].IsDown;

    /// <summary>A tick of every cut, in bay order, and the end of those that are done by it.</summary>
    private void Cut(long tick)
    {
        foreach (var bot in _bots)
        {
            if (bot.Doing != LegKind.Cut)
            {
                continue;
            }

            var taken = TakeAboard(bot, bot.CutsPerTick, _left[bot.At]);
            _left[bot.At] -= taken;

            // Asked of the bot that took the last of the rock, so once a rock, and before any cut ends, so that every bot at it is still
            // there to be counted.
            if (taken > 0 && _left[bot.At] == 0)
            {
                NoteSplit(bot.At, tick);
            }
        }

        foreach (var bot in _bots)
        {
            if (bot.Doing == LegKind.Cut && IsDoneTaking(bot, _left[bot.At]))
            {
                EndCut(bot, tick + 1);
            }
        }
    }

    /// <summary>
    /// A tick's worth of a rock or a heap goes into a bot, and how much that was: never more than there is, than it has room for, or
    /// than the craft's hold has beside everything landed and carried.
    /// </summary>
    private long TakeAboard(Bot bot, long rate, long left)
    {
        var room = Math.Min(bot.Reading.Hold - bot.Cargo, _hold - _spokenFor);
        var taken = Math.Min(Math.Min(rate, room), left);
        bot.Cargo += taken;
        _spokenFor += taken;
        return taken;
    }

    /// <summary>Whether a cut or a load is over: the bot is full, there is no more of it, or the craft's hold is spoken for.</summary>
    private bool IsDoneTaking(Bot bot, long left) => bot.Cargo >= bot.Reading.Hold || left == 0 || _spokenFor >= _hold;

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
        var sharing = Array.FindAll(_bots, b => b.HasCut && b.At == rock);
        if (sharing.Length > 1 && Array.Exists(sharing, b => b.Cargo < b.Reading.Hold))
        {
            var shares = Array.ConvertAll(sharing, b => new BotShare(b.Bay, b.Cargo - b.CargoBefore));
            _notes.Add((tick + 1, new RunNote(RunNoteKind.Split, shares[0].Bay, rock, Shares: shares, At: tick + 1)));
        }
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
                bot.Cargo = 0;
            }

            bot.End(tick + 1);
            if (bot.Retreats && bot.At == 0)
            {
                bot.IsOff = true;
            }

            if (bot.At > 0 && _left[bot.At] == 0)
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
            _notes.Add((start, new RunNote(
                _rules.Swarm is null ? RunNoteKind.NoRockMatched : RunNoteKind.NothingMatched, bot.Bay, bot.NoMatchAt, Ticks: tick - start, At: start)));
        }

        bot.NoMatchStart = null;
    }

    private FieldRun Finish(long workTicks, ItemId item)
    {
        // Not read off the recall: a crew recalled for another reason may still all go down.
        var lost = IsLost;
        foreach (var bot in _bots)
        {
            bot.End(workTicks);
            EndNoMatch(bot, workTicks);
            if (!bot.EverLeft)
            {
                // A bot that never left says why once, by the rule that kept it, and not again as a wait at the craft.
                _notes.RemoveAll(n => n.Note.IsWait && n.Note.Bay == bot.Bay);
                _notes.Add((0, bot.Lack == BotLack.None
                    ? new RunNote(bot.Stayed, bot.Bay)
                    : new RunNote(RunNoteKind.StayedAboard, bot.Bay, Lack: bot.Lack, Reading: bot.Reading)));
            }
        }

        var report = _notes.OrderBy(n => n.Tick).ThenBy(n => n.Note.Bay).Select(n => n.Note).ToList();
        if (_recall == RecallCause.WorkLimit)
        {
            report.Add(new RunNote(RunNoteKind.WorkLimit));
        }

        // Not by the recall alone: a bot that falls loaded after it takes its cargo out of the count again.
        var missed = Math.Min(_left.Sum(), _hold - _spokenFor);
        if (_recall == RecallCause.HoldFull && _spokenFor >= _hold)
        {
            report.Add(new RunNote(RunNoteKind.HoldFull));
        }
        else if (missed > 0 && !lost)
        {
            var untargeted = Enumerable.Range(1, _rocks.Count).Where(k => !_targeted[k]).ToList();
            report.Add(new RunNote(RunNoteKind.Short, Amount: missed, Untargeted: untargeted));
        }

        NoteTheReturn(lost, report);
        foreach (var drone in _drones)
        {
            drone.End(workTicks);
        }

        // The paths are copied to their length: a run is kept as long as its mission is, and a list that grew by doubling
        // would keep up to as much again for nothing. A crew of nobody tells nothing: its report would blame programs nobody flew.
        return new FieldRun(
            workTicks, item, lost ? 0 : _spokenFor, Math.Min(AllThere, _hold), _rocks, _bots.Select(b => b.Reading).ToList(),
            _bots.Select(b => b.Legs).ToList(), _bots.Select(b => b.Bay).ToList(), _bots.Length > 0 ? report : Array.Empty<RunNote>(),
            _bots.Select(b => b.Path.ToArray()).ToList(), _drones.Select(d => d.Legs).ToList(), _drones.Select(d => d.Path.ToArray()).ToList(),
            lost, _bots.Select(b => new BotOutcome(b.EverLeft, b.DownAt, b.Damage.Broken)).ToList(),
            _drones.Select(d => d.DownAt).ToList(), _shots.ToArray(), _rules.Swarm);
    }
}
