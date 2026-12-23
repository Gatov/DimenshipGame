using System.Globalization;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// One bot of a crew, the program it flies (mining bot programs spec, Decision 7) and the bay it flies from, counted from
/// 1. A bay of 0 is the next in order, so a crew named with no bays fills bays 1, 2 and so on.
/// </summary>
public sealed record CrewMember(ItemId Bot, FacilityProgram Program, int Bay = 0);

/// <summary>What a bot is doing over one leg of a field trip.</summary>
public enum LegKind
{
    /// <summary>At the craft, with nothing to do.</summary>
    Docked,

    /// <summary>Flying from one place to another.</summary>
    Fly,

    /// <summary>Away from the craft, doing nothing: a rock someone else is cutting, or no target.</summary>
    Wait,

    /// <summary>Cutting a rock free.</summary>
    Cut,

    /// <summary>At the craft, putting its load into the hold.</summary>
    Unload,
}

/// <summary>
/// One leg of one bot's trip: <see cref="Kind"/> from tick <see cref="Start"/> to <see cref="End"/> (exclusive), from
/// place <see cref="From"/> to place <see cref="To"/>, where place 0 is the craft and place k is Rock k. A leg that goes
/// nowhere has the two equal. <see cref="Cargo"/> is the load in the bot's hands over the leg: what it carries, or, for a
/// cut, the load it is cutting free. A bot's legs tile the work from tick 0 with no gap, so the animation can play any
/// tick of it.
/// </summary>
public sealed record BotLeg(LegKind Kind, long Start, long End, int From, int To, long Cargo);

/// <summary>What a line of a field trip's report is about (mining bot programs spec, Decision 6).</summary>
public enum RunNoteKind
{
    NeverLeft,
    Waited,
    HeldCargo,
    Short,
    HoldFull,
    WorkLimit,
    KeptAtCraft,
    NeverMatched,
    NoRockMatched,
}

/// <summary>
/// One line of a field trip's report: what a program made a bot do that the player may want to change, or why the trip
/// ended. Bays and rocks are numbered from 1; a number a note does not use is 0. <see cref="Untargeted"/> is a short
/// trip's rocks no bot ever targeted, and null on any other note.
/// </summary>
public sealed record RunNote(
    RunNoteKind Kind, int Bay, int Rock, int OtherBay, long Ticks, long Amount, IReadOnlyList<int>? Untargeted = null)
{
    /// <summary>
    /// The line as the Missions panel shows it: <c>BOT 2 WAITED 16 S AT ROCK 1: BOT 1 WAS CUTTING IT</c>. A field's
    /// rocks are weighed, so a shortfall reads in kilograms.
    /// </summary>
    public static string Text(RunNote note)
    {
        ArgumentNullException.ThrowIfNull(note);
        return note.Kind switch
        {
            RunNoteKind.NeverLeft => $"BOT {note.Bay} NEVER LEFT: NO RULE GAVE IT A TARGET",
            RunNoteKind.Waited => $"BOT {note.Bay} WAITED {note.Ticks} S AT ROCK {note.Rock}: BOT {note.OtherBay} WAS CUTTING IT",
            RunNoteKind.HeldCargo => $"BOT {note.Bay} HELD CARGO {note.Ticks} S: NO RULE RETURNS IT",
            RunNoteKind.Short => note.Untargeted is { Count: > 0 } rocks
                ? $"{Kg(note.Amount)} SHORT: NO BOT TARGETED {RocksWords(rocks)}"
                : $"{Kg(note.Amount)} SHORT",
            RunNoteKind.HoldFull => "THE HOLD IS FULL",
            RunNoteKind.WorkLimit => "RECALLED AT THE WORK LIMIT",
            RunNoteKind.KeptAtCraft => $"BOT {note.Bay} NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT",
            RunNoteKind.NeverMatched => $"BOT {note.Bay} NEVER LEFT: NO ROCK MATCHED ITS TARGET",
            RunNoteKind.NoRockMatched =>
                $"BOT {note.Bay} WAITED {note.Ticks} S {(note.Rock == 0 ? "AT THE CRAFT" : $"AT ROCK {note.Rock}")}: NO ROCK MATCHED ITS TARGET",
            _ => throw new ArgumentOutOfRangeException(nameof(note), note.Kind, "A note the report does not word."),
        };
    }

    /// <summary>Equal when every number is equal and the untargeted rocks are the same rocks, so two runs compare.</summary>
    public bool Equals(RunNote? other) =>
        other is not null && Kind == other.Kind && Bay == other.Bay && Rock == other.Rock && OtherBay == other.OtherBay
        && Ticks == other.Ticks && Amount == other.Amount
        && (Untargeted ?? Array.Empty<int>()).SequenceEqual(other.Untargeted ?? Array.Empty<int>());

    public override int GetHashCode() => HashCode.Combine(Kind, Bay, Rock, OtherBay, Ticks, Amount);

    private static string Kg(long milliUnits)
    {
        var whole = milliUnits / Units.MilliPerUnit;
        var fraction = milliUnits % Units.MilliPerUnit;
        var digits = whole.ToString("N0", CultureInfo.InvariantCulture);
        return fraction == 0
            ? $"{digits} KG"
            : $"{digits}.{fraction.ToString("000", CultureInfo.InvariantCulture).TrimEnd('0')} KG";
    }

    /// <summary><c>ROCK 5</c>, <c>ROCKS 5 TO 8</c>, <c>ROCKS 2, 5 TO 6 AND 8</c>: runs of numbers, in order.</summary>
    private static string RocksWords(IReadOnlyList<int> rocks)
    {
        var runs = new List<string>();
        for (var i = 0; i < rocks.Count;)
        {
            var j = i;
            while (j + 1 < rocks.Count && rocks[j + 1] == rocks[j] + 1)
            {
                j++;
            }

            runs.Add(j == i ? $"{rocks[i]}" : $"{rocks[i]} TO {rocks[j]}");
            i = j + 1;
        }

        var list = runs.Count == 1 ? runs[0] : $"{string.Join(", ", runs.Take(runs.Count - 1))} AND {runs[^1]}";
        return rocks.Count == 1 ? $"ROCK {list}" : $"ROCKS {list}";
    }
}

/// <summary>
/// A rock field trip worked out whole, before the craft leaves (mining bot programs spec, Decisions 3 to 5): every bot's
/// legs, what lands, in what order the rocks were cut, and the report. It is a function of the site, the dock, the crew
/// and the catalog and of nothing else: no clock, no random number, nothing cached. So the kernel, the launch screen and
/// the animation read one answer, a save need store only the crew's programs, and the same launch is the same trip.
/// <para>
/// The rules, as the plan's Global Constraints write them. Each tick, every bot not mid-activity reads its program in bay
/// order, seeing the targets set before it this tick; a flight, a cut and an unload, once begun, always finish. RETURN
/// rules are read first, and a RETURN action drops the target and skips TARGET. A TARGET action is the action reached even
/// when no rock answers it. A bot flies to its target, then cuts it if nobody is cutting it, it carries nothing, and the
/// load fits the hold beside what is landed, carried and being cut; otherwise it waits. A cut leaves the rock gone and the
/// load in the bot's hands. The craft recalls the crew, whatever their programs say, once no rock left would fit the hold
/// or the tick reaches the field's work limit; a recalled bot flies home and unloads. The work ends at the first tick on
/// which every bot is at the craft, idle and empty after that tick's reads.
/// </para>
/// <para>
/// A rock whose load no longer fits the hold counts as gone, for targeting and for the recall. What is landed, carried and
/// being cut only grows, so a rock that does not fit never fits again, and a bot is never sent to wait by one for ever.
/// With equal loads, as shipped, this is exactly the spec's "the hold is full".
/// </para>
/// <para>
/// <see cref="Hold"/> is the most the trip could land (<see cref="MostLanded(StratumDefinition, FacilityArchetype?)"/>),
/// which a reading of its progress measures against, so a short trip reads short of the hold and not full of what it
/// happened to land. <see cref="Bays"/> is the bay each of <see cref="Bots"/> flew from, going up: a craft whose bay 1
/// was left empty sends its one bot from bay 2, and the report and the scene say bay 2.
/// </para>
/// <para>
/// Two runs are equal when everything they say is: the lists are compared by what they hold, so a test, a snapshot or
/// a cache can compare whole runs, as a record of lists would not.
/// </para>
/// </summary>
public sealed record SiteRun(
    long WorkTicks,
    ItemId Item,
    long Landed,
    IReadOnlyList<IReadOnlyList<BotLeg>> Bots,
    IReadOnlyList<int> CutOrder,
    IReadOnlyList<RunNote> Report,
    long Hold,
    IReadOnlyList<int> Bays)
{
    /// <inheritdoc/>
    public bool Equals(SiteRun? other) =>
        other is not null
        && WorkTicks == other.WorkTicks
        && Item == other.Item
        && Landed == other.Landed
        && Hold == other.Hold
        && Bots.Count == other.Bots.Count
        && Bots.Zip(other.Bots).All(pair => pair.First.SequenceEqual(pair.Second))
        && CutOrder.SequenceEqual(other.CutOrder)
        && Report.SequenceEqual(other.Report)
        && Bays.SequenceEqual(other.Bays);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(WorkTicks);
        hash.Add(Item);
        hash.Add(Landed);
        hash.Add(Hold);
        foreach (var rock in CutOrder)
        {
            hash.Add(rock);
        }

        foreach (var bay in Bays)
        {
            hash.Add(bay);
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// The most a trip to a field site can land: its rocks' total, or the craft's hold if that is less. What a launch
    /// holds room for in the pad's hold, whatever the crew's programs will do.
    /// </summary>
    public static long MostLanded(StratumDefinition site, FacilityArchetype? dock)
    {
        ArgumentNullException.ThrowIfNull(site);
        var field = site.Field ?? throw new ArgumentException($"'{site.Id}' is not a rock field.", nameof(site));
        var total = field.Rocks.Sum(r => r.Load);
        return dock?.CraftHold is { } hold ? Math.Min(total, hold) : total;
    }

    /// <summary>The trip <paramref name="crew"/>, in bay order, flies at <paramref name="site"/>'s rock field.</summary>
    public static SiteRun Of(StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(crew);
        ArgumentNullException.ThrowIfNull(catalog);
        var field = site.Field ?? throw new ArgumentException($"'{site.Id}' is not a rock field.", nameof(site));
        var item = site.Yields.Count == 1
            ? site.Yields[0].Item
            : throw new ArgumentException($"'{site.Id}' yields {site.Yields.Count} items; a field yields one.", nameof(site));
        var bays = crew.Select((member, i) => member.Bay > 0 ? member.Bay : i + 1).ToList();
        if (bays.Zip(bays.Skip(1)).Any(pair => pair.Second <= pair.First))
        {
            throw new ArgumentException($"A crew's bays go up in bay order; these are {string.Join(", ", bays)}.", nameof(crew));
        }

        if (crew.Count == 0)
        {
            return new SiteRun(
                0, item, 0, Array.Empty<IReadOnlyList<BotLeg>>(), Array.Empty<int>(), Array.Empty<RunNote>(), MostLanded(site, dock), bays);
        }

        return new Trip(field, dock?.CraftHold ?? long.MaxValue, crew, bays, catalog).Fly(item, MostLanded(site, dock), bays);
    }

    private enum Doing
    {
        Nothing,
        Flying,
        Cutting,
        Unloading,
    }

    /// <summary>Why a bot with no target stood still, the last time it did before the recall: what a bot that never left says.</summary>
    private enum Stay
    {
        NoTargetRule,
        ReturnRule,
        NoMatch,
    }

    private enum Recall
    {
        None,
        HoldFull,
        Cleared,
        WorkLimit,
    }

    /// <summary>The per-tick state of one trip: locals of <see cref="Of"/>, gathered so the steps can be named.</summary>
    private sealed class Trip
    {
        private readonly RockField _field;
        private readonly long _hold;
        private readonly Bot[] _bots;
        private readonly bool[] _gone;
        private readonly int[] _cutBy;
        private readonly bool[] _targeted;
        private readonly List<int> _cutOrder = new();
        private readonly List<(long Tick, RunNote Note)> _notes = new();
        private long _landed;
        private Recall _recall;

        public Trip(RockField field, long hold, IReadOnlyList<CrewMember> crew, IReadOnlyList<int> bays, ContentCatalog catalog)
        {
            _field = field;
            _hold = hold;
            _gone = new bool[field.Rocks.Count + 1];
            _cutBy = new int[field.Rocks.Count + 1];
            _targeted = new bool[field.Rocks.Count + 1];
            _bots = crew.Select((member, i) => new Bot(bays[i], member.Program, SpeedOf(member.Bot, catalog))).ToArray();
        }

        public SiteRun Fly(ItemId item, long mostLanded, IReadOnlyList<int> bays)
        {
            for (var tick = 0L; ; tick++)
            {
                if (_recall == Recall.None)
                {
                    _recall = RecallAt(tick);
                }

                foreach (var bot in _bots)
                {
                    Read(bot, tick);
                }

                if (_bots.All(b => b.Doing == Doing.Nothing && b.At == 0 && b.Cargo == 0))
                {
                    return Finish(tick, item, mostLanded, bays);
                }

                foreach (var bot in _bots)
                {
                    Step(bot, tick);
                }
            }
        }

        private Recall RecallAt(long tick)
        {
            if (tick >= _field.WorkLimit)
            {
                return Recall.WorkLimit;
            }

            // A rock someone is cutting is no rock left: it will be gone, and its load is already counted.
            if (Enumerable.Range(1, _field.Rocks.Count).Any(k => !_gone[k] && _cutBy[k] == 0 && Fits(_field.Rocks[k - 1].Load)))
            {
                return Recall.None;
            }

            return Enumerable.Range(1, _field.Rocks.Count).Any(k => !_gone[k] && _cutBy[k] == 0) ? Recall.HoldFull : Recall.Cleared;
        }

        /// <summary>A rock a bot may hold as its target: there, and either being cut or with a load that fits the hold.</summary>
        private bool Targetable(int rock) => !_gone[rock] && (_cutBy[rock] != 0 || Fits(_field.Rocks[rock - 1].Load));

        public long HeaviestLoad => _field.Rocks.Max(r => r.Load);

        private bool Fits(long load) => Committed() + load <= _hold;

        private long Committed() =>
            _landed + _bots.Sum(b => b.Cargo) + Enumerable.Range(1, _field.Rocks.Count).Where(k => _cutBy[k] != 0).Sum(k => _field.Rocks[k - 1].Load);

        private void Read(Bot bot, long tick)
        {
            if (bot.Doing != Doing.Nothing)
            {
                bot.Record(tick, Leg(bot), startedNow: false);
                return;
            }

            if (bot.Target is { } held && !Targetable(held))
            {
                bot.Target = null;
            }

            // A recall comes first and overrides the program (named rules spec, Decision 6): no rule runs, so none picks a
            // rock the bot will never fly to and marks it targeted, which the short trip's list would then leave out.
            var cycle = new BotCycle(this, bot);
            if (_recall == Recall.None)
            {
                RuleRunner.Run(bot.Program, cycle);
                if (bot.Target is { } picked)
                {
                    _targeted[picked] = true;
                }
            }

            if (_recall != Recall.None || cycle.GoHome)
            {
                EndNoMatch(bot);
                bot.Target = null;
                if (bot.At != 0)
                {
                    Start(bot, tick, Doing.Flying, 0, Flight(bot, bot.At, 0));
                }
                else if (bot.Cargo > 0)
                {
                    Start(bot, tick, Doing.Unloading, 0, _field.UnloadTicks);
                }
                else
                {
                    if (_recall == Recall.None)
                    {
                        bot.Stayed = Stay.ReturnRule;
                    }

                    Idle(bot, tick, 0);
                }

                return;
            }

            if (bot.Target is not { } rock)
            {
                // No target: no TARGET action was reached, or the one reached found no rock to answer it. The second is a
                // wait the report names wherever the bot is; the first matters only to a bot that never leaves.
                bot.Stayed = cycle.ReachedTarget ? Stay.NoMatch : Stay.NoTargetRule;
                if (cycle.ReachedTarget)
                {
                    NoMatch(bot, tick);
                }
                else
                {
                    EndNoMatch(bot);
                }

                Idle(bot, tick, 0);
                return;
            }

            EndNoMatch(bot);
            if (bot.At != rock)
            {
                Start(bot, tick, Doing.Flying, rock, Flight(bot, bot.At, rock));
            }
            else if (_cutBy[rock] == 0 && bot.Cargo == 0 && Fits(_field.Rocks[rock - 1].Load))
            {
                _cutBy[rock] = bot.Bay;
                Start(bot, tick, Doing.Cutting, rock, _field.CutTicks);
            }
            else
            {
                Idle(bot, tick, bot.Cargo == 0 ? _cutBy[rock] : 0);
            }
        }

        /// <summary>
        /// The rock a TARGET action picks, or null when none is left (target picker spec, Decision 3). Each rock that can
        /// still be targeted is a candidate numbered as the field numbers it, with its distance from where the bot stands
        /// (mm, the milli-unit of m), its locks (the <b>other</b> bots targeting it, so a bot alone on a rock reads 0) and
        /// its load; <see cref="TargetPicker"/> does the rest. A target of another kind than the field's matches nothing.
        /// </summary>
        public int? Choose(Bot bot, SetTarget target)
        {
            if (target.Kind != _field.Kind)
            {
                return null;
            }

            var candidates = new List<TargetCandidate>();
            for (var k = 1; k <= _field.Rocks.Count; k++)
            {
                if (!Targetable(k))
                {
                    continue;
                }

                var rock = k;
                var numbers = new Dictionary<string, long>
                {
                    [TargetProperties.Distance.Id] = Math.Abs(Position(rock) - Position(bot.At)),
                    [TargetProperties.Locks.Id] = _bots.Count(o => o != bot && o.Target == rock),
                };
                foreach (var carried in Rock.Carried)
                {
                    numbers[carried] = _field.Rocks[rock - 1].Number(carried)!.Value;
                }

                candidates.Add(new TargetCandidate(rock, numbers, NoTags));
            }

            return TargetPicker.Pick(target.Stages, candidates);
        }

        private static readonly IReadOnlyDictionary<string, string> NoTags = new Dictionary<string, string>();

        private void Start(Bot bot, long tick, Doing doing, int to, long ticks)
        {
            if (bot.Cargo > 0 && to == 0 && bot.HeldSince is { } since)
            {
                // Any tick a loaded bot spends on anything but its way home is cargo held: a program that returns it starts
                // home the tick its cut ends, so there is no threshold to pass and none to tune.
                var held = tick - since;
                if (held > 0)
                {
                    _notes.Add((since, new RunNote(RunNoteKind.HeldCargo, bot.Bay, bot.HeldFrom, 0, held, 0)));
                }

                bot.HeldSince = null;
            }

            bot.Doing = doing;
            bot.Destination = to;
            bot.Left = Math.Max(1, ticks);
            if (doing == Doing.Flying)
            {
                bot.EverLeft = true;
            }

            bot.Record(tick, Leg(bot), startedNow: true);
            EndWait(bot);
        }

        private void Idle(Bot bot, long tick, int blocker)
        {
            var leg = Leg(bot);
            bot.Record(tick, leg, startedNow: false);
            if (blocker == 0 || leg.Kind != LegKind.Wait)
            {
                EndWait(bot);
                return;
            }

            if (bot.WaitStart is null || bot.WaitRock != bot.At || bot.WaitBlocker != blocker)
            {
                EndWait(bot);
                bot.WaitStart = tick;
                bot.WaitRock = bot.At;
                bot.WaitBlocker = blocker;
            }

            bot.WaitTicks = tick + 1 - bot.WaitStart.Value;
        }

        /// <summary>One more tick a bot stands with no rock to answer its TARGET action, where it is.</summary>
        private void NoMatch(Bot bot, long tick)
        {
            if (bot.NoMatchStart is null || bot.NoMatchAt != bot.At)
            {
                EndNoMatch(bot);
                bot.NoMatchStart = tick;
                bot.NoMatchAt = bot.At;
            }

            bot.NoMatchTicks = tick + 1 - bot.NoMatchStart.Value;
        }

        private void EndNoMatch(Bot bot)
        {
            if (bot.NoMatchStart is { } start)
            {
                _notes.Add((start, new RunNote(RunNoteKind.NoRockMatched, bot.Bay, bot.NoMatchAt, 0, bot.NoMatchTicks, 0)));
            }

            bot.NoMatchStart = null;
        }

        private void EndWait(Bot bot)
        {
            if (bot.WaitStart is { } start)
            {
                _notes.Add((start, new RunNote(RunNoteKind.Waited, bot.Bay, bot.WaitRock, bot.WaitBlocker, bot.WaitTicks, 0)));
            }

            bot.WaitStart = null;
        }

        /// <summary>What the bot is doing this tick, as a leg one tick long.</summary>
        private BotLeg Leg(Bot bot) => bot.Doing switch
        {
            Doing.Flying => new BotLeg(LegKind.Fly, 0, 0, bot.At, bot.Destination, bot.Cargo),
            Doing.Cutting => new BotLeg(LegKind.Cut, 0, 0, bot.At, bot.At, _field.Rocks[bot.At - 1].Load),
            Doing.Unloading => new BotLeg(LegKind.Unload, 0, 0, 0, 0, bot.Cargo),
            _ => new BotLeg(bot.At == 0 ? LegKind.Docked : LegKind.Wait, 0, 0, bot.At, bot.At, bot.Cargo),
        };

        private void Step(Bot bot, long tick)
        {
            if (bot.Doing == Doing.Nothing || --bot.Left > 0)
            {
                return;
            }

            switch (bot.Doing)
            {
                case Doing.Flying:
                    bot.At = bot.Destination;
                    break;
                case Doing.Cutting:
                    var rock = bot.At;
                    _cutBy[rock] = 0;
                    _gone[rock] = true;
                    _cutOrder.Add(rock);
                    bot.Cargo = _field.Rocks[rock - 1].Load;
                    bot.Target = null;
                    bot.HeldSince = tick + 1;
                    bot.HeldFrom = rock;
                    break;
                case Doing.Unloading:
                    _landed += bot.Cargo;
                    bot.Cargo = 0;
                    break;
            }

            bot.Doing = Doing.Nothing;
        }

        private SiteRun Finish(long workTicks, ItemId item, long mostLanded, IReadOnlyList<int> bays)
        {
            foreach (var bot in _bots)
            {
                EndWait(bot);
                EndNoMatch(bot);
                if (!bot.EverLeft)
                {
                    // A bot that never left says why once, by the rule that kept it, and not again as a wait at the craft.
                    _notes.RemoveAll(n => n.Note.Kind == RunNoteKind.NoRockMatched && n.Note.Bay == bot.Bay);
                    var kind = bot.Stayed switch
                    {
                        Stay.ReturnRule => RunNoteKind.KeptAtCraft,
                        Stay.NoMatch => RunNoteKind.NeverMatched,
                        _ => RunNoteKind.NeverLeft,
                    };
                    _notes.Add((0, new RunNote(kind, bot.Bay, 0, 0, 0, 0)));
                }
            }

            var report = _notes.OrderBy(n => n.Tick).ThenBy(n => n.Note.Bay).Select(n => n.Note).ToList();
            if (_recall == Recall.WorkLimit)
            {
                report.Add(new RunNote(RunNoteKind.WorkLimit, 0, 0, 0, 0, 0));
            }

            if (_recall == Recall.HoldFull)
            {
                report.Add(new RunNote(RunNoteKind.HoldFull, 0, 0, 0, 0, 0));
            }
            else if (_landed < mostLanded)
            {
                var untargeted = Enumerable.Range(1, _field.Rocks.Count).Where(k => !_targeted[k]).ToList();
                report.Add(new RunNote(RunNoteKind.Short, 0, 0, 0, 0, mostLanded - _landed, untargeted));
            }

            return new SiteRun(
                workTicks, item, _landed, _bots.Select(b => b.Legs(workTicks)).ToList(), _cutOrder.ToList(), report, mostLanded, bays);
        }

        private long Position(int place) => place == 0 ? 0 : _field.Rocks[place - 1].DistanceMm;

        private long Flight(Bot bot, int from, int to)
        {
            var distance = Math.Abs(Position(from) - Position(to));
            return Math.Max(1, (distance + bot.Speed - 1) / bot.Speed);
        }

        private static long SpeedOf(ItemId bot, ContentCatalog catalog) =>
            catalog.Item(bot)?.Speed is > 0 and var speed
                ? speed
                : throw new ArgumentException($"'{bot}' has no speed; a bot that flies a field needs one.", nameof(catalog));
    }

    /// <summary>One bot's state over a trip, and the legs it has flown.</summary>
    private sealed class Bot(int bay, FacilityProgram program, long speed)
    {
        private readonly List<BotLeg> _legs = new();
        private BotLeg? _open;

        public int Bay { get; } = bay;

        public FacilityProgram Program { get; } = program;

        public long Speed { get; } = speed;

        public int At { get; set; }

        public Doing Doing { get; set; }

        public int Destination { get; set; }

        public long Left { get; set; }

        public long Cargo { get; set; }

        public int? Target { get; set; }

        public bool EverLeft { get; set; }

        public long? HeldSince { get; set; }

        public int HeldFrom { get; set; }

        public long? WaitStart { get; set; }

        public int WaitRock { get; set; }

        public int WaitBlocker { get; set; }

        public Stay Stayed { get; set; }

        public long? NoMatchStart { get; set; }

        public int NoMatchAt { get; set; }

        public long NoMatchTicks { get; set; }

        public long WaitTicks { get; set; }

        /// <summary>Adds one tick to the leg under way, or opens a new one when the bot began something or changed.</summary>
        public void Record(long tick, BotLeg now, bool startedNow)
        {
            if (_open is { } open && !startedNow && open.Kind == now.Kind && open.From == now.From && open.To == now.To
                && open.Cargo == now.Cargo)
            {
                _open = open with { End = tick + 1 };
                return;
            }

            if (_open is not null)
            {
                _legs.Add(_open);
            }

            _open = now with { Start = tick, End = tick + 1 };
        }

        public IReadOnlyList<BotLeg> Legs(long workTicks)
        {
            var legs = new List<BotLeg>(_legs);
            if (_open is { } open && open.Start < workTicks)
            {
                legs.Add(open with { End = workTicks });
            }

            return legs;
        }
    }

    /// <summary>
    /// A bot's cycle (named rules spec, Decision 5): its three facts, read as the actions above left them, and what those
    /// actions set. <c>return to craft</c> sets the bot going home and drops its target, so a target line below it picks
    /// again and overwrites the return. A target line while a target is held changes nothing: the target holds until its
    /// rock is gone or a return drops it, since choosing again each tick would turn an unconditional
    /// <c>target = rock / sort by distance high first</c> into a bot flying between the ends of the field, the farthest rock
    /// flipping on each arrival, and landing nothing. A pick that finds nothing sets no target and leaves going home as it
    /// was. <see cref="ReachedTarget"/> says a target line was reached: read only when the cycle ends with no target and
    /// not going home, it means a pick found nothing, which the report names.
    /// A bot program cannot name a need, a stock or a fill.
    /// </summary>
    private sealed class BotCycle(Trip trip, Bot bot) : IProgramCycle
    {
        public bool GoHome { get; private set; }

        public bool ReachedTarget { get; private set; }

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case ReturnToCraft:
                    GoHome = true;
                    bot.Target = null;
                    break;
                case SetTarget target:
                    ReachedTarget = true;
                    if (bot.Target is null && trip.Choose(bot, target) is { } rock)
                    {
                        bot.Target = rock;
                        GoHome = false;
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

        public int StoragePercentFull => 0;

        /// <summary>Of the heaviest rock's load, which is the most a bot of this run is ever given.</summary>
        public int CargoPercentFull => (int)(bot.Cargo * 100 / trip.HeaviestLoad);

        public bool? StockCovers(ItemId item, int batches) => false;
    }
}
