using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State;

/// <summary>
/// Simulated time.
/// <para>
/// <see cref="Tick"/> is the only thing the simulation advances on. How many ticks a real second buys is the shell's driver's to say, and
/// is not here: a tick must cost the same whatever the speed, or a faster game becomes a different one, and a speed the player happened
/// to leave running is not a preference to save, so every load resumes paused.
/// </para>
/// </summary>
public sealed class OperationalClock
{
    public long Tick { get; set; }

    /// <summary>Saved, because it is a preference the player set.</summary>
    public bool AutoPauseOnCriticalAlert { get; set; }
}

/// <summary>
/// Per-domain generator state.
/// <para>
/// Seeds are per domain — missions, hazards, salvage — rather than one global generator, so that
/// drawing a mission result cannot shift what a later production tie-break returns. A single stream
/// makes every consumer order-coupled to every other, which is the classic way a deterministic
/// simulation stops being one.
/// </para>
/// <para>
/// A stream value is <b>the generator's advanced state, not the seed it started from</b>. Saving
/// the seed would replay every draw the world has already made the next time it loads.
/// </para>
/// </summary>
public sealed class RandomState
{
    public required ulong[] Streams { get; init; }

    /// <summary>A new world's streams, each begun as one appended to an older save is (<see cref="Extended"/>).</summary>
    public static RandomState FromSeed(ulong seed) => new RandomState { Streams = Array.Empty<ulong>() }.Extended(seed);

    /// <summary>
    /// Draws the next number of one domain's stream and keeps the advanced state, so the draw is not made again after a
    /// load. Only that domain's stream moves, which is what the streams are apart for.
    /// </summary>
    public ulong Next(RngDomain domain) => Content.SeededSequence.Step(ref Streams[(int)domain]);

    /// <summary>
    /// Extends a save made before a domain was appended, rather than failing on it. Domains are
    /// append-only, so a shorter array is an older save and never a re-pointed one.
    /// </summary>
    public RandomState Extended(ulong seed)
    {
        var domains = Enum.GetValues<RngDomain>().Length;
        if (Streams.Length >= domains)
        {
            return this;
        }

        var streams = new ulong[domains];
        Array.Copy(Streams, streams, Streams.Length);
        for (var i = Streams.Length; i < domains; i++)
        {
            // Split-mix the domain index into the seed so two domains of one world do not start
            // life as the same generator.
            streams[i] = seed + (ulong)(i + 1) * 0x9E3779B97F4A7C15UL;
        }

        return new RandomState { Streams = streams };
    }
}

/// <summary>
/// Every task, by id. Executors hold ids; the registry holds bodies — a task is referenced from an
/// executor queue, an order and the journal, and only one of those can own it.
/// <para>
/// <b>Completed tasks retire.</b> "Every task, by id" cannot mean every task ever. A registry that
/// only grows is a snapshot rebuild and a planner pass that both grow without bound, and a save
/// that grows forever. A finished task leaves the live registry for a bounded retired window, on
/// the same terms as the journal's event bound.
/// </para>
/// </summary>
public sealed class TaskRegistry
{
    /// <summary>
    /// How many finished tasks are remembered. Bounded on the same terms as the journal's events:
    /// the trigger for revisiting one is the trigger for revisiting the other.
    /// </summary>
    public const int RetiredCapacity = 512;

    private readonly Dictionary<TaskId, TaskInstance> _byId = new();
    private readonly List<TaskInstance> _order = new();
    private readonly List<TaskId> _retired = new();

    public long NextTaskId { get; set; }

    /// <summary>
    /// Tasks in the order they were queued, live ones and retired ones alike. A retired task keeps
    /// its body until the window rolls past it: a task that vanished the instant it finished would
    /// leave the console and the inspector with nothing to say about work the player just watched
    /// happen. Production and transport share one list, in the order they were made.
    /// </summary>
    public IReadOnlyList<TaskInstance> All => _order;

    /// <summary>Finished tasks still inside the retired window, oldest first.</summary>
    public IReadOnlyList<TaskId> Retired => _retired;

    public TaskId Mint() => new(++NextTaskId);

    public void Add(TaskInstance task)
    {
        _byId[task.Id] = task;
        _order.Add(task);
    }

    public TaskInstance? Task(TaskId id) => _byId.GetValueOrDefault(id);

    /// <summary>
    /// Moves a finished task out of the live registry's window of finished tasks. It stays
    /// addressable as a retired id until the window rolls past it. Only a standing order or haul can
    /// finish into it now: a job is forgotten with its order and a haul as it lands (<see cref="Forget"/>).
    /// </summary>
    public void Retire(TaskId id)
    {
        if (!_byId.ContainsKey(id))
        {
            return;
        }

        _retired.Add(id);
        while (_retired.Count > RetiredCapacity)
        {
            Forget(_retired[0]);
            _retired.RemoveAt(0);
        }
    }

    /// <summary>
    /// Drops a task that has rolled out of the retired window. This is the whole point of the
    /// window: the registry only ever grew before, so a snapshot rebuild projected every task ever
    /// queued — a session that ran for an hour paid for all of it, and a save would have carried all
    /// of it too.
    /// <para>
    /// Internal, for the room programs' tasks, which never enter the window (room programs spec): a
    /// haul is forgotten as soon as it finishes, and an order's jobs when the order leaves the
    /// <see cref="OrderBook"/>. Through the window, hauls would push an unfinished order's finished jobs
    /// out of memory while the order still reads them.
    /// </para>
    /// </summary>
    internal void Forget(TaskId id)
    {
        if (_byId.Remove(id, out var task))
        {
            _order.Remove(task);
        }
    }
}

/// <summary>
/// What the campaign knows. Unlocks live here rather than in the catalog because they answer yes to
/// both halves of the question that sorts the tiers: they change during play, and they differ
/// between two players running the same build.
/// </summary>
public sealed class ProgressLedger
{
    public HashSet<Simulation.SchematicId> UnlockedSchematics { get; } = new();

    /// <summary>What the codex may show.</summary>
    public HashSet<ItemId> DiscoveredItems { get; } = new();

    /// <summary>
    /// One-shot tutorial marks. Story flags are not kept here: they are
    /// <see cref="WorldState.StoryFlags"/>, which opens what waits for them and is
    /// drift-checked against the catalog's unlocks on every load. A story mark written here would open
    /// nothing and be checked by nothing.
    /// </summary>
    public HashSet<string> Flags { get; } = new();
}

/// <summary>
/// An expedition: a craft sent from a Launch Pad to a site and back (<c>SimulationEngine.Launch</c>,
/// <c>AdvanceExpeditions</c>). Every mission is kept for the life of the campaign; views filter to
/// the current ones (spec Decision 13). Three things about the shape were load-bearing before any
/// mission existed, and still are.
/// <para>
/// <see cref="Dock"/> is an ordinary executor with a queue, so nothing here is built as a parallel
/// system. And <see cref="FieldSeed"/> is the mission's own and not the world's stream read again, so a trip is the
/// same trip whatever was launched after it. (A mission once
/// named the plan whose shortage it was mounted to fix; it went with the plans, room programs plan,
/// Task 12, and nothing had ever set it.)
/// </para>
/// </summary>
public sealed class Mission
{
    public required MissionId Id { get; init; }

    public required Content.StratumId Target { get; init; }

    public required MissionKind Kind { get; init; }

    public MissionPhase Phase { get; set; } = MissionPhase.Preparing;

    public required ExecutorId Dock { get; init; }

    public required long DepartedAtTick { get; init; }

    /// <summary>
    /// The tick the current timed phase ends (<see cref="MissionPhase.Preparing"/> through
    /// <see cref="MissionPhase.Inbound"/>); the saved name predates the lifecycle. Each transition
    /// adds the next phase's length, read from the site at that moment, so this stored tick is the
    /// one truth about when the phase ends: a content edit reaches a mission in flight at its next
    /// phase and never moves the end of the one it is in. In <see cref="MissionPhase.Unloading"/>
    /// and after, it keeps the tick the craft docked.
    /// <para>
    /// Plan 1 stored the whole round trip's end here. No released build has written a mission, so
    /// the new reading needs no save upgrader, and the save stays version 4.
    /// </para>
    /// </summary>
    public long ArrivesAtTick { get; set; }

    /// <summary>The bots that went out, which come home to the pad's hangar.</summary>
    public List<ItemAmount> Manifest { get; } = new();

    /// <summary>
    /// The program each bay flew, in bay order: a whole copy taken at the launch, so a program changed, renamed or
    /// deleted while the trip is away changes nothing in flight, and the trip a save resumes is the trip that left
    /// (mining bot programs spec, Decision 7). Empty at a site that is no rock field, whose bots run no program.
    /// </summary>
    public List<FacilityProgram> Crew { get; } = new();

    /// <summary>
    /// The bay each bot flew from, counted from 1, going up, one per bot: the numbers the launch screen gave them, which
    /// the trip's run and its drawing keep (a craft whose bay 1 was left empty flies its bot from bay 2).
    /// </summary>
    public List<int> Bays { get; } = new();

    /// <summary>
    /// Which bots fly, one per bay and in bay order beside <see cref="Bays"/> (bots are individuals spec, Decision 1).
    /// They stay named when the trip is over, so a finished trip can still say who flew it; where each one is now is
    /// the bot's own to say (<see cref="Bot.Hangar"/>, <see cref="Bot.Mission"/>), and one that a trip has lost is on the roster no
    /// more. Empty at a site that asks for no bot.
    /// </summary>
    public List<BotId> Bots { get; } = new();

    /// <summary>
    /// What each bot carried as it left, one a bot and parallel to <see cref="Bots"/> (bot equipment spec, Decision 7). A
    /// trip under way, its report and its replay are worked out again whenever they are read, and from this alone: read off
    /// the roster, a refit would change what a past trip is said to have done. Which bot flew is the roster's to answer, and
    /// what it could do is this one's. A site that is no field has it too, though nothing there reads it.
    /// </summary>
    public List<BotBuild> Builds { get; } = new();

    /// <summary>
    /// What each bot was called, one a bot and parallel to <see cref="Bots"/> (drone swarm spec, Decision 18), so that the report of a
    /// trip that lost them can still say who did what. A bot renamed while it is away is renamed here too, since the name it is lost
    /// under is the last it had. A bot still on the roster is called what the roster says (<see cref="Presentation.BotNames"/>).
    /// </summary>
    public List<string> Names { get; } = new();

    /// <summary>
    /// The pad's hold, where the yield lands. The bots land in the pad's hangar instead, found from
    /// the dock and not stored here, because the dock already saves its hangar.
    /// </summary>
    public required StorageId Destination { get; init; }

    /// <summary>
    /// The number the launch drew from <see cref="RngDomain.Mission"/>, from which the trip's rock field is grown (seeded
    /// rock field spec, Decision 1). The field itself is never saved: the site's rules and this answer it. Null at a site
    /// that is no field, where nothing is drawn, and never 0 for that, since 0 is a seed like any other.
    /// </summary>
    public ulong? FieldSeed { get; init; }

    /// <summary>
    /// Launched and not yet landed: from <see cref="MissionPhase.Preparing"/> through
    /// <see cref="MissionPhase.Unloading"/>. One definition, because the launch guard, the phase
    /// that advances missions and the room held back for a return must agree on which missions
    /// are under way, or a hold reserves for a trip the pad thinks is over.
    /// <para>
    /// Preparing and unloading count although the craft is on the pad for both. A pad that could
    /// launch again while its craft prepares would stack a second trip on one craft; and room
    /// held from the launch onwards is what makes a call-back while preparing always fit, since
    /// the bots it puts back are part of the cargo the hold already keeps room for.
    /// </para>
    /// </summary>
    public bool IsUnderWay => MissionPhases.IsUnderWay(Phase);
}

/// <summary>Missions, and the counter that mints their ids.</summary>
public sealed class MissionLedger
{
    public long NextMissionId { get; set; }

    public List<Mission> Missions { get; } = new();

    public MissionId Mint() => new(++NextMissionId);
}

/// <summary>
/// One bot: who it is, what it keeps, and where it is (bots are individuals spec, Decision 1).
/// </summary>
public sealed class Bot
{
    public required BotId Id { get; init; }

    /// <summary>
    /// Its frame and what is in each of its sockets (bot equipment spec, Decision 2). The frame is the bot's for good, and a
    /// build on another is refused loudly here: its unit is stock of its frame, so the hangar would hold a bot nobody is named
    /// for beside one with no stock. What it can do is <see cref="BotReading.Of"/>'s to say.
    /// </summary>
    public required BotBuild Build
    {
        get => _build!;
        set => _build = _build is null || _build.Frame == value.Frame
            ? value
            : throw new InvalidOperationException($"Bot {Id} is a '{_build.Frame}' and cannot be made a '{value.Frame}'.");
    }

    private BotBuild? _build;

    /// <summary>What it is as stock: the frame's item, which is what storage and a manifest hold.</summary>
    public ItemId Kind => Build.Frame;

    /// <summary>
    /// The letters it was named by: its frame's, and its first tool's purpose's if it had a tool (bot equipment spec, Decision
    /// 5). Kept, because a bot fitted with another tool since no longer says what they were, and its <see cref="Serial"/> is
    /// counted among the bots of these letters.
    /// </summary>
    public required string Letters { get; init; }

    /// <summary>Which of its <see cref="Letters"/> it is, counted from 1 in the order they were enrolled and never used twice.</summary>
    public required long Serial { get; init; }

    /// <summary>
    /// What it is called: the name it was given as it was enrolled (<see cref="BotDesignation.For"/>), or the one the player
    /// gave it since (<see cref="RenameBot"/>). Kept here and not worked out, against the rule for labels, because the player
    /// may have typed it, and because one worked out from content would change under them. No two bots have the
    /// <see cref="BotDesignation.Same"/> name.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The program it keeps: a reference, not a copy, so bots may share one and an edit reaches them all. Null for a bot
    /// whose tool no program is for, such as one with a camera, and for a bot with no tool.
    /// </summary>
    public ProgramId? Program { get; set; }

    /// <summary>
    /// The hangar it stands in, or null while it is away. Exactly one of this, <see cref="Mission"/> and <see cref="Factory"/>
    /// is set.
    /// </summary>
    public StorageId? Hangar { get; set; }

    /// <summary>The trip under way it is on, from the launch to the landing, or null while it is on none.</summary>
    public MissionId? Mission { get; set; }

    /// <summary>
    /// The factory it is being refitted at (bot equipment spec, Decision 9), from the tick the factory loads the job until the
    /// bot stands whole in its hangar again, the way there and the way back with it. Null at any other time: a bot whose refit
    /// is ordered and not loaded is still in its hangar.
    /// </summary>
    public ExecutorId? Factory { get; set; }
}

/// <summary>
/// One unit of a bot's frame on its way to <paramref name="Hangar"/>, and who it will be there: a new bot, made to
/// <paramref name="Design"/>, or <paramref name="Bot"/>, one of the roster's coming home from a factory. Exactly one of the
/// two is set.
/// <para>
/// A line carries a frame in halves and as stock, which says nothing of what was fitted, so this is written the tick the
/// unit is put down in its factory. The oldest entry of a frame is met by the first whole unit of it: two of one frame
/// are the same stock, and which of them a factory made is not a thing the hangar could tell.
/// </para>
/// </summary>
public sealed record Homebound(StorageId Hangar, ItemId Frame, BotDesign? Design, BotId? Bot);

/// <summary>
/// Every bot the vessel has, in the order they were enrolled, and the counters that mint their ids and serials. A bot leaves it one way
/// only, lost with its trip (<see cref="MissionPhase.Lost"/>), and is then named by the missions it flew and nothing else that lasts.
/// <para>
/// The material stays in storage: a whole bot in a hangar is 1,000 milli-units of its item, as it was before bots had
/// names, and this says who each of them is. The two hold one fact twice on purpose, because a hangar's volume, a line's
/// cargo and an order's goal are all counted in items; <b>the bots here whose hangar is a storage are the whole bots of
/// that storage's stock not set aside for a call</b> (<see cref="WorldState.FreeWholeUnitsOf"/>), after every tick and every command, and a save that breaks it is refused.
/// </para>
/// </summary>
public sealed class BotRoster
{
    /// <summary>The last id given out. Ids are never used again, as a mission's are not.</summary>
    public long NextBotId { get; set; }

    /// <summary>
    /// The last serial given out for each pair of letters, <c>HM</c>, or a frame's alone, <c>H</c>. Kept, not counted from
    /// the roster, so a bot that is gone leaves neither its serial nor its name to the next one built, whose trips would then
    /// read as the old one's.
    /// </summary>
    public Dictionary<string, long> NextSerial { get; } = new(StringComparer.Ordinal);

    public List<Bot> Bots { get; } = new();

    /// <summary>
    /// The bots made or refitted and not yet standing whole in their hangar, in the order their runs were finished
    /// (<see cref="State.Homebound"/>). Kept here and not read off the orders, because a unit once made comes home
    /// whatever becomes of its order.
    /// </summary>
    public List<Homebound> Homebound { get; } = new();

    /// <summary>The bot called this, in any capitals, or null. <paramref name="except"/> is not asked, so a bot may keep its own name.</summary>
    public Bot? Named(string name, BotId? except = null) => Bots.Find(b => b.Id != except && BotDesignation.Same(b.Name, name));

    /// <summary>
    /// Names the next bot of these letters and puts it on the roster with its <paramref name="build"/>, standing in
    /// <paramref name="hangar"/>: the frame's letter, and the letter of what its tool is for, or null with no tool. The letters
    /// and the program are the caller's to find (<see cref="WorldState.Enrol"/>), since they are the catalog's to say, and so is
    /// <paramref name="wasLost"/>: whether a bot that is gone went by a name, which none is then given, or its trips would read as the new one's.
    /// </summary>
    internal Bot Enrol(BotBuild build, char frame, char? purpose, StorageId hangar, ProgramId? program, Func<string, bool> wasLost)
    {
        var letters = $"{frame}{purpose}";
        var serial = NextSerial.GetValueOrDefault(letters) + 1;
        NextSerial[letters] = serial;
        var name = BotDesignation.For(frame, purpose, serial, candidate => Named(candidate) is not null || wasLost(candidate));
        var bot = new Bot
        {
            Id = new BotId(++NextBotId), Build = build, Letters = letters, Serial = serial, Name = name, Program = program, Hangar = hangar,
        };
        Bots.Add(bot);
        return bot;
    }

    public Bot? Find(BotId id) => Bots.Find(b => b.Id == id);
}

/// <summary>
/// A live condition, which is not a journal event and must not be conflated with one. An event is a
/// historical fact, already emitted and immutable. An alert persists until its cause clears,
/// carries a severity and a root cause, and carries player state — acknowledged, pinned — which is
/// the reason alerts are saved at all.
/// </summary>
public sealed class Alert
{
    public required AlertId Id { get; init; }

    public required AlertSeverity Severity { get; init; }

    public required AlertCode Code { get; init; }

    /// <summary>The node, line or quest it is about.</summary>
    public required string SubjectId { get; init; }

    public required long RaisedAtTick { get; init; }

    public PostponeReason? RootCause { get; set; }

    /// <summary>
    /// The other party, when the condition has one. Settable, because what an alert's subject waits
    /// behind can change while the condition stays, and the alert is the same alert.
    /// </summary>
    public string? RelatedSubjectId { get; set; }

    public bool Acknowledged { get; set; }

    public bool Pinned { get; set; }
}

/// <summary>
/// Live alerts, and the counter that mints their ids. Nothing raises one today (see
/// <see cref="AlertCode"/>); the ledger is saved so the alerts the telemetry work raises have a seat.
/// </summary>
public sealed class AlertLedger
{
    public long NextAlertId { get; set; }

    public List<Alert> Alerts { get; } = new();

    public AlertId Mint() => new(++NextAlertId);
}

/// <summary>
/// The bounded event ring the engine keeps, plus the total ever emitted. Saved, because a console
/// that goes blank on load is a bug report.
/// </summary>
public sealed class JournalLedger
{
    /// <summary>
    /// How many events are remembered. The console shows the recent past, not the whole run, and an
    /// unbounded buffer is a memory leak with a scrollbar.
    /// </summary>
    public const int Capacity = 512;

    public Queue<SimEvent> Events { get; } = new();

    public long TotalEmitted { get; set; }

    public void Emit(SimEvent entry)
    {
        Events.Enqueue(entry);
        TotalEmitted++;
        while (Events.Count > Capacity)
        {
            Events.Dequeue();
        }
    }
}

/// <summary>
/// The programs the player wrote (facility programs spec, Decision 8), and the counter that mints ids here. They
/// are state and not content: an edit changes what every facility running one does, in this campaign alone.
/// </summary>
public sealed class ProgramLedger
{
    private readonly List<FacilityProgram> _written = new();

    public long NextInstanceId { get; set; }

    /// <summary>The player's programs, in the order written.</summary>
    public IReadOnlyList<FacilityProgram> Written => _written;

    /// <summary>
    /// An id for a program about to be written. From the one counter, so a deleted program's id is never given
    /// to another, which a facility or a screen still naming the old one would then be shown.
    /// </summary>
    public ProgramId MintWritten() =>
        new(ProgramId.WrittenPrefix + (++NextInstanceId).ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>Keeps a program, in the place of the one with its id or after the last.</summary>
    internal void Write(FacilityProgram program)
    {
        var at = _written.FindIndex(p => p.Id == program.Id);
        if (at < 0)
        {
            _written.Add(program);
        }
        else
        {
            _written[at] = program;
        }
    }

    internal void Forget(ProgramId id) => _written.RemoveAll(p => p.Id == id);
}

/// <summary>
/// A word or a tactic the vessel found in the program of drones it beat, and the trip that brought it (fighter programs spec, Decision 20). The trip is kept so that its
/// report can say so whenever it is read: worked out again from the run, an old trip would claim what a later one had found first.
/// </summary>
public sealed record Find(FindId Id, MissionId Trip);
