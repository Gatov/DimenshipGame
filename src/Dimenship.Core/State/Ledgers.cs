using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State;

/// <summary>
/// Simulated time, and how fast real time buys it.
/// <para>
/// <see cref="Tick"/> is the only thing the simulation advances on: <b>TimeFlow scales how many
/// ticks a real second buys and nothing else.</b> A tick must cost the same whatever the flow, or
/// 4× becomes a different game rather than a faster one.
/// </para>
/// </summary>
public sealed class OperationalClock
{
    public long Tick { get; set; }

    /// <summary>
    /// Session state, not saved: every load resumes paused. A speed the player happened to leave
    /// running is not a preference they expressed.
    /// </summary>
    public TimeFlow Flow { get; set; } = TimeFlow.Paused;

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

    public static RandomState FromSeed(ulong seed)
    {
        var domains = Enum.GetValues<RngDomain>().Length;
        var streams = new ulong[domains];
        for (var i = 0; i < domains; i++)
        {
            // Split-mix the domain index into the seed so two domains of one world do not start
            // life as the same generator.
            streams[i] = seed + (ulong)(i + 1) * 0x9E3779B97F4A7C15UL;
        }

        return new RandomState { Streams = streams };
    }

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
    /// <see cref="WorldState.StoryFlags"/>, which opens the sites that wait for them and is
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

    public List<RobotId> Group { get; } = new();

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
    /// the trip's report and the Programs screen keep (a craft whose bay 1 was left empty flies its bot from bay 2).
    /// </summary>
    public List<int> Bays { get; } = new();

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
/// Installed copies with parameters of their own (<see cref="ProgramInstanceId"/>) are declared, not filled.
/// </summary>
public sealed class ProgramLedger
{
    private readonly List<FacilityProgram> _written = new();

    public long NextInstanceId { get; set; }

    /// <summary>The player's programs, in the order written.</summary>
    public IReadOnlyList<FacilityProgram> Written => _written;

    public ProgramInstanceId Mint() => new(++NextInstanceId);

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
/// One socket on a robot, and the storage that holds whatever is fitted into it.
/// <para>
/// The pair rather than the storage alone, because the socket is what content names and the
/// storage is only where its contents live: a frame declares the socket, and the socket's category
/// is what accepts a drill and refuses a thruster.
/// </para>
/// </summary>
public sealed record RobotSocket(Content.SocketId Socket, StorageId Storage);

/// <summary>
/// A robot: a frame, the sockets that frame declares, and what condition it is in. The domain is
/// declared, not designed — no catalog names a frame or a fitting yet — but the shape of the
/// loadout is fixed here, because it is the one part that is expensive to change later.
/// <para>
/// <b>Sockets, rather than a list of what is installed.</b> A flat list of fitted ids cannot
/// express an empty socket; it can only express a shorter list, and a robot mid-refit would come
/// back off a save reading as a smaller machine. The empty socket is the whole of the refit
/// downtime argument — between removing the old core and installing the new one the socket is
/// genuinely empty, so the machine genuinely runs at its unequipped rating, and nobody has to
/// model "60% upgraded". There is one entry per socket the frame declares, from the moment the
/// robot is built, whether or not anything is in it.
/// </para>
/// <para>
/// What is fitted is not here at all: a socket is a storage of capacity one, so the fitting is an
/// item in that storage. That is what makes installing and removing ordinary
/// <see cref="Transfer"/> tasks rather than a refit state machine, and it is why a robot away on a
/// mission cannot be reconfigured — its sockets are simply unreachable by transport.
/// </para>
/// </summary>
public sealed class Robot
{
    public required RobotId Id { get; init; }

    public required Content.RobotFrameId Frame { get; init; }

    public string? NameOverride { get; set; }

    /// <summary>
    /// The frame's sockets and the storage behind each, in the frame's declaration order. Every
    /// socket the frame declares appears; an empty one is an entry whose storage holds nothing.
    /// </summary>
    public List<RobotSocket> Sockets { get; } = new();

    public long IntegrityPermille { get; set; } = 1000;

    public RobotGroupId? Group { get; set; }

    public MissionId? OnMission { get; set; }
}

/// <inheritdoc cref="Robot"/>
public sealed class RobotLedger
{
    public long NextRobotId { get; set; }

    public List<Robot> Robots { get; } = new();

    public RobotId Mint() => new(++NextRobotId);
}

/// <summary>
/// The case graph's seat in the save. Declared and empty: the domain is deferred by the spec, and
/// two things about it are worth recording before anything fills it.
/// <para>
/// The Case Board is explicitly a <b>different graph</b> from the vessel schematic, and must not
/// reuse <c>BaseGraphLayout</c>, <c>NodePlacement</c> or the base graph's projection — sharing them
/// would be the exact confusion the GDD warns against. And readiness is <b>derived</b> from the
/// case graph, so it is snapshot-only and never state: a readiness evaluator that stored its
/// conclusions would be a second source of truth.
/// </para>
/// </summary>
public sealed class CaseLedger;
