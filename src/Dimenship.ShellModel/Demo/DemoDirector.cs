using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Demo;

/// <summary>Where the director stands within the current beat.</summary>
public enum DirectorStage
{
    /// <summary>The beat is on screen and waiting to be read and acknowledged.</summary>
    Briefing,

    /// <summary>The player has acknowledged a directive and its objectives are being watched.</summary>
    Tracking,

    /// <summary>The last beat has been acknowledged. Nothing further happens.</summary>
    Finished,
}

/// <summary>
/// Walks a list of <see cref="Beat"/>s and ticks each beat's objectives off the snapshot. It is
/// durable by design (publisher demo spec, D5): it is the director the tutorial and the campaign
/// will use too, and only the beat list handed to it is the demo's. A director written around the
/// demo's story would be thrown away the day a second sequence needed one.
/// <para>
/// An objective latches. Once a snapshot has shown it done it stays ticked even if the world
/// moves on, because the player did the thing, and a checklist that un-ticks when the stock they
/// used is spent again would read as having undone their work.
/// </para>
/// <para>
/// <see cref="Observe"/> latches in every stage but advances only from <see cref="DirectorStage.Tracking"/>.
/// A briefing is read before anything is counted done: were it to advance on a met objective, a
/// beat whose objectives the world already satisfies would vanish the moment it opened. The
/// latch still runs while briefing, so acknowledging a beat that is already done enters Tracking
/// and the next observation moves on.
/// </para>
/// <para>
/// The director still changes nothing. It reads the program it is handed on each
/// <see cref="Observe"/> and the resolver it is given, which is the demo's stand-in for the real
/// program runtime, and it asks nothing of the world beyond the snapshot. A beat names where to go
/// next through <see cref="Beat.Next"/>, so a fix can loop back without a second director, and a
/// <see cref="BeatKind.Debrief"/> beat judges the latest watch trip by the program that trip
/// launched with, never by the program on screen when it landed: a player who fixes the program
/// while the craft is away has not yet tested the fix.
/// </para>
/// The state is session-lifetime and never goes into a kernel save. A presenter's checkpoint keeps
/// it beside the save as a <see cref="DirectorMemory"/>, through <see cref="Remember"/> and <see cref="Restore"/>.
/// </summary>
public sealed class DemoDirector
{
    private readonly IReadOnlyList<Beat> _beats;
    private readonly DebriefSource? _debrief;

    /// <summary>Each watch trip seen, with the program handed in on the call that first saw it.</summary>
    private readonly SortedDictionary<long, (MissionId Id, MissionProgram Program)> _captured = new();

    private readonly HashSet<MissionId> _debriefed = new();
    private bool[] _ticks;
    private int _attempts;
    private int _failures;

    // The last observation, kept so a jump or a debrief taken on Acknowledge reads the world as it
    // last was, which is the only world there is to read between two snapshots.
    private WorldSnapshot? _snapshot;
    private MissionProgram _program = new(Array.Empty<MissionRule>());
    private bool _programOpen;

    /// <param name="debrief">
    /// What a <see cref="BeatKind.Debrief"/> beat judges. Null for a sequence with no debrief, in
    /// which case such a beat reads like a plate.
    /// </param>
    public DemoDirector(IReadOnlyList<Beat> beats, DebriefSource? debrief = null)
    {
        if (beats.Count == 0)
            throw new ArgumentException("A director needs at least one beat to walk.");

        // A beat's id is how a Next names its target and how a checkpoint file is named, so two
        // beats sharing one would send a jump, or a restore, to whichever came first.
        var seen = new HashSet<string>();
        foreach (var beat in beats)
        {
            if (!seen.Add(beat.Id))
                throw new ArgumentException($"Two beats share the id '{beat.Id}'; a beat's id must name one beat.");
        }

        _beats = beats;
        _debrief = debrief;
        _ticks = new bool[beats[0].Objectives.Count];
    }

    /// <summary>The position of <see cref="Current"/> in the beat list. After the last beat it stays there.</summary>
    public int Index { get; private set; }

    /// <summary>
    /// Zero on the first beat, plus one for every beat entered after it, a <see cref="Beat.Next"/>
    /// jump included. <see cref="Index"/> repeats when the demo loops through a fix, so it cannot
    /// say which pass a checkpoint was taken on, and two checkpoints of one beat would collide.
    /// </summary>
    public int Visit { get; private set; }

    public Beat Current => _beats[Index];

    public DirectorStage Stage { get; private set; } = DirectorStage.Briefing;

    /// <summary>
    /// Whether the player asked for this beat's hint. It resets with each new beat, so a hint
    /// shown for one never carries over to the next.
    /// </summary>
    public bool HintShown { get; private set; }

    /// <summary>
    /// The latch, one entry per objective of <see cref="Current"/>, in order. Empty for a beat
    /// with no objectives.
    /// </summary>
    public IReadOnlyList<bool> Ticks => _ticks;

    /// <summary>The latest trip judged, or null before the first debrief.</summary>
    public DebriefRecord? LastDebrief { get; private set; }

    /// <summary>
    /// The tick the lead went to Mara, which the acknowledge of a <see cref="Beat.SubmitsLead"/> beat
    /// records from the last snapshot observed, or null before it did. Her reply is timed from it, so
    /// it is in <see cref="Remember"/> and a jump restores it rather than restarting her clock.
    /// </summary>
    public long? LeadSubmittedAt { get; private set; }

    /// <summary>
    /// Whether the beat is waiting on Mara: tracking, the lead submitted, and some objective that is
    /// not <see cref="Objective.Suggested"/> still unticked. Fast-forward reads it as something under
    /// way, because in the wait for her reply nothing else may be, and F8 must still run to it.
    /// </summary>
    public bool ReplyPending =>
        Stage == DirectorStage.Tracking && LeadSubmittedAt is not null && RequiredOpen();

    /// <summary>Whether an objective of the current beat that is not suggested is still unticked.</summary>
    private bool RequiredOpen()
    {
        for (var i = 0; i < _ticks.Length; i++)
        {
            if (!_ticks[i] && !Current.Objectives[i].Suggested)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether the fix hint is on offer: the latest trip failed and so did one before it. The first
    /// failure is the demo's point and is left to the player to read in the trace, and a clean recording
    /// needs no hint, so neither offers one.
    /// </summary>
    public bool DebriefHintAvailable =>
        LastDebrief is { Failures: >= 2, Outcome.Kind: not OutcomeKind.Recorded };

    /// <summary>
    /// The player has read the beat. A beat with nothing to track moves on, and one with
    /// objectives starts tracking them. Nothing happens once tracking or finished.
    /// </summary>
    public void Acknowledge()
    {
        if (Stage != DirectorStage.Briefing)
            return;

        if (Current.SubmitsLead)
            LeadSubmittedAt = _snapshot?.Tick;

        if (Current.Objectives.Count == 0)
            MoveOn();
        else
            Stage = DirectorStage.Tracking;
    }

    /// <summary>
    /// Reveal the current beat's hint. A beat with no hint has nothing to reveal, so this only
    /// sets the flag and the view, which has nothing to show, shows nothing. Nothing happens once finished.
    /// </summary>
    public void ShowHint()
    {
        if (Stage != DirectorStage.Finished)
            HintShown = true;
    }

    /// <summary>
    /// Record any watch trip not seen before against <paramref name="program"/>, latch every
    /// objective of the current beat the state shows done, and advance if the beat is being tracked
    /// and every one that is not suggested is now ticked. True only when this call advanced a beat.
    /// </summary>
    /// <remarks>
    /// A trip is captured on the first call that sees it, with the program handed in on that call.
    /// A craft launches from a press the shell makes and the next snapshot shows it, so that is the
    /// program the player had when they pressed. Capturing at landing would judge the program on
    /// screen then, and a fix made mid-flight would be credited to a trip that never flew it.
    /// </remarks>
    public bool Observe(WorldSnapshot snapshot, MissionProgram program, bool programOpen)
    {
        if (Stage == DirectorStage.Finished)
            return false;

        _snapshot = snapshot;
        _program = program;
        _programOpen = programOpen;
        CaptureLaunches();

        var state = State();
        for (var i = 0; i < _ticks.Length; i++)
        {
            if (!_ticks[i] && Current.Objectives[i].Done(state))
                _ticks[i] = true;
        }

        if (Stage != DirectorStage.Tracking || RequiredOpen())
            return false;

        MoveOn();
        return true;
    }

    /// <summary>
    /// Whether <see cref="Observe"/> on this world would tick an objective now: the director is
    /// tracking and some objective of the current beat that is not yet ticked holds. It reads the
    /// state exactly as <see cref="Observe"/> would build it and writes nothing: no trip is
    /// captured, no objective latches and the last observation is left alone. Fast-forward asks it
    /// once a tick, and a question that captured a launch would credit it to whatever program was on
    /// screen then, which is the mid-flight fix <see cref="Observe"/> exists to refuse.
    /// </summary>
    public bool WouldTick(WorldSnapshot snapshot, MissionProgram program, bool programOpen)
    {
        if (Stage != DirectorStage.Tracking)
            return false;

        var state = State(snapshot, program, programOpen);
        for (var i = 0; i < _ticks.Length; i++)
        {
            if (!_ticks[i] && Current.Objectives[i].Done(state))
                return true;
        }

        return false;
    }

    private DemoState State() => State(_snapshot!, _program, _programOpen);

    private DemoState State(WorldSnapshot snapshot, MissionProgram program, bool programOpen) =>
        new(snapshot, program, programOpen, new HashSet<MissionId>(_debriefed), LastDebrief, LeadSubmittedAt);

    private void CaptureLaunches()
    {
        if (_debrief is null)
            return;

        foreach (var mission in _snapshot!.Missions)
        {
            if (mission.Site == _debrief.Site)
                _captured.TryAdd(mission.Id.Value, (mission.Id, _program));
        }
    }

    /// <summary>
    /// The program <paramref name="mission"/> launched with, or null for a trip the director has
    /// not seen launch (another site's, or one it never observed). The animation reads this rather
    /// than the program on screen, for the reason a debrief does: a player who edits the program
    /// while the craft is away has not changed what the craft is doing.
    /// </summary>
    public MissionProgram? ProgramOf(MissionId mission) =>
        _captured.TryGetValue(mission.Value, out var trip) ? trip.Program : null;

    private void MoveOn()
    {
        // Checked before anything is touched. A beat that chooses its successor reads the world,
        // and with no observation there is none to read: taking the following beat instead would
        // send a restored debrief down the wrong branch with no error to show for it.
        if (_snapshot is null && Current.Next is not null)
            throw new InvalidOperationException(
                $"Beat '{Current.Id}' chooses its successor from the world, and this director has not observed one. Observe the restored world before leaving the beat.");

        HintShown = false;

        var target = Current.Next?.Invoke(State());
        if (target is not null)
        {
            var found = -1;
            for (var i = 0; i < _beats.Count; i++)
            {
                if (_beats[i].Id == target)
                {
                    found = i;
                    break;
                }
            }

            if (found < 0)
                throw new InvalidOperationException($"Beat '{Current.Id}' names '{target}' as its next, and no beat has that id.");

            Index = found;
        }
        else if (Index + 1 >= _beats.Count)
        {
            Stage = DirectorStage.Finished;
            return;
        }
        else
        {
            Index++;
        }

        Visit++;
        Stage = DirectorStage.Briefing;
        _ticks = new bool[Current.Objectives.Count];

        if (Current.Kind == BeatKind.Debrief)
            Judge();
    }

    /// <summary>
    /// Judge the latest delivered, unjudged trip by the program it launched with, and retire it and
    /// every trip before it. An earlier trip that landed unjudged is retired, not judged: the player
    /// is asking about their latest fix, and a stale failure reported over it would read as the
    /// fix not working.
    /// </summary>
    private void Judge()
    {
        if (_debrief is null || _snapshot is null)
            return;

        var delivered = _snapshot.Missions
            .Where(m => m.Site == _debrief.Site && m.Phase == MissionPhase.Delivered
                        && _captured.ContainsKey(m.Id.Value) && !_debriefed.Contains(m.Id))
            .Select(m => m.Id)
            .ToList();
        if (delivered.Count == 0)
            return;

        var latest = delivered.MaxBy(id => id.Value);
        var outcome = _debrief.Resolve(_captured[latest.Value].Program);

        _attempts++;
        if (outcome.Kind != OutcomeKind.Recorded)
            _failures++;

        foreach (var (key, trip) in _captured)
        {
            if (key <= latest.Value)
                _debriefed.Add(trip.Id);
        }

        LastDebrief = new DebriefRecord(latest, outcome, _attempts, _failures);
    }

    /// <summary>
    /// What a checkpoint must keep of this director: its place and everything it has learned. The
    /// ticks and the hint are left out on purpose, because a checkpoint is taken as a beat opens.
    /// </summary>
    public DirectorMemory Remember() => new(
        Visit,
        Index,
        _captured.Select(c => new CapturedTrip(c.Key, c.Value.Program)).ToList(),
        _debriefed.Select(id => id.Value).Order().ToList(),
        _attempts,
        _failures,
        LastDebrief?.Mission.Value,
        LeadSubmittedAt);

    /// <summary>
    /// Put this director back where <paramref name="memory"/> was taken, on that beat's briefing
    /// with nothing ticked and no hint shown. It works on a director that has never observed
    /// anything, which is the case that matters: a checkpoint is loaded into a fresh one.
    /// <para>
    /// Everything is checked before anything is assigned. A refusal that had already moved
    /// <see cref="Index"/> would leave a director standing on one beat with another beat's
    /// debrief, and the caller, told the restore failed, would carry on with it.
    /// </para>
    /// <para>
    /// The last debrief is rebuilt by running the resolver on the captured program, never read
    /// back, so it cannot disagree with the program. The observation the director last read is
    /// dropped, because it is a snapshot of a world the caller has just replaced.
    /// </para>
    /// <para>
    /// <see cref="Observe"/> must come before the beat is left. A beat's <see cref="Beat.Next"/>
    /// reads the world and <see cref="LastDebrief"/>, so moving on from a restored beat that has
    /// one, with nothing observed, throws rather than quietly taking the following beat.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentException">The memory does not fit this director's beats or debrief source.</exception>
    public void Restore(DirectorMemory memory)
    {
        if (memory.Index < 0 || memory.Index >= _beats.Count)
            throw new ArgumentException($"The memory stands on beat {memory.Index}, and the director has {_beats.Count} beats.");
        if (memory.Visit < 0 || memory.Attempts < 0 || memory.Failures < 0)
            throw new ArgumentException("The memory holds a negative visit, attempt or failure count.");
        if (memory.LeadSubmittedAt < 0)
            throw new ArgumentException($"The memory has the lead submitted at tick {memory.LeadSubmittedAt}, before time began.");

        var captured = new SortedDictionary<long, (MissionId Id, MissionProgram Program)>();
        foreach (var trip in memory.Captured)
        {
            if (!captured.TryAdd(trip.Mission, (new MissionId(trip.Mission), trip.Program)))
                throw new ArgumentException($"The memory captures mission {trip.Mission} twice.");
        }

        var debriefed = new HashSet<MissionId>();
        foreach (var id in memory.Debriefed)
        {
            if (!captured.ContainsKey(id))
                throw new ArgumentException($"The memory has mission {id} debriefed, and no captured trip is that mission.");
            debriefed.Add(new MissionId(id));
        }

        DebriefRecord? last = null;
        if (memory.LastDebrief is { } lastId)
        {
            if (_debrief is null)
                throw new ArgumentException("The memory has a last debrief, and this director has no debrief source to judge it by.");
            if (!captured.TryGetValue(lastId, out var trip))
                throw new ArgumentException($"The memory's last debrief is mission {lastId}, and no captured trip is that mission.");
            last = new DebriefRecord(new MissionId(lastId), _debrief.Resolve(trip.Program), memory.Attempts, memory.Failures);
        }

        _captured.Clear();
        foreach (var (key, trip) in captured)
            _captured.Add(key, trip);
        _debriefed.Clear();
        _debriefed.UnionWith(debriefed);
        _attempts = memory.Attempts;
        _failures = memory.Failures;
        LastDebrief = last;
        LeadSubmittedAt = memory.LeadSubmittedAt;
        Visit = memory.Visit;
        Index = memory.Index;
        Stage = DirectorStage.Briefing;
        HintShown = false;
        _ticks = new bool[Current.Objectives.Count];
        _snapshot = null;
    }
}
