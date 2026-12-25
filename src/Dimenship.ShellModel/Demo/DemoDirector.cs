using Dimenship.Core.Simulation;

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
/// The director changes nothing and asks nothing of the world beyond what <see cref="Observe"/> is handed. It walks the
/// beats in order and enters each once, so a beat's place in the list says everything a checkpoint
/// needs about it.
/// </para>
/// The state is session-lifetime and never goes into a kernel save. A presenter's checkpoint keeps
/// it beside the save as a <see cref="DirectorMemory"/>, through <see cref="Remember"/> and <see cref="Restore"/>.
/// </summary>
public sealed class DemoDirector
{
    private readonly IReadOnlyList<Beat> _beats;
    private bool[] _ticks;

    // The last observation, kept so an acknowledge can read the tick the lead went to Mara.
    private WorldSnapshot? _snapshot;

    public DemoDirector(IReadOnlyList<Beat> beats)
    {
        if (beats.Count == 0)
            throw new ArgumentException("A director needs at least one beat to walk.");

        // A beat's id is how a presenter's jump finds its checkpoint, so two beats sharing one would
        // send the jump to whichever came first.
        var seen = new HashSet<string>();
        foreach (var beat in beats)
        {
            if (!seen.Add(beat.Id))
                throw new ArgumentException($"Two beats share the id '{beat.Id}'; a beat's id must name one beat.");
        }

        _beats = beats;
        _ticks = new bool[beats[0].Objectives.Count];
    }

    /// <summary>The position of <see cref="Current"/> in the beat list. After the last beat it stays there.</summary>
    public int Index { get; private set; }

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

    /// <summary>
    /// The tick the lead went to Mara, which the acknowledge of a <see cref="Beat.SubmitsLead"/> beat
    /// records from the last snapshot observed, or null before it did. Her reply is timed from it, so
    /// it is in <see cref="Remember"/> and a jump restores it rather than restarting her clock.
    /// </summary>
    public long? LeadSubmittedAt { get; private set; }

    /// <summary>
    /// Whether the beat is waiting on Mara: tracking, the lead submitted, and an <see cref="Objective.Awaited"/>
    /// objective still unticked. Fast-forward reads it as something under way, because in the wait for her reply nothing
    /// else may be, and F8 must still run to it. Only that objective, and not any one still open: a step that waits on the
    /// player has nothing to run to.
    /// </summary>
    public bool ReplyPending =>
        Stage == DirectorStage.Tracking && LeadSubmittedAt is not null
        && _ticks.Where((ticked, i) => !ticked && Current.Objectives[i].Awaited).Any();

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
    /// Latch every objective of the current beat the state shows done, and advance if the beat is
    /// being tracked and every one that is not suggested is now ticked. True only when this call
    /// advanced a beat. <paramref name="cameraFitted"/> is <see cref="DemoState.CameraFitted"/>, which the caller reads
    /// because no snapshot holds the draft it may be in.
    /// </summary>
    public bool Observe(WorldSnapshot snapshot, bool cameraFitted = false)
    {
        if (Stage == DirectorStage.Finished)
            return false;

        _snapshot = snapshot;

        var state = new DemoState(snapshot, LeadSubmittedAt, cameraFitted);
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
    /// state exactly as <see cref="Observe"/> would build it and writes nothing: no objective latches
    /// and the last observation is left alone. Fast-forward asks it once a tick, and a question that
    /// latched would tick a checklist the presenter has not been shown.
    /// </summary>
    public bool WouldTick(WorldSnapshot snapshot, bool cameraFitted = false)
    {
        if (Stage != DirectorStage.Tracking)
            return false;

        var state = new DemoState(snapshot, LeadSubmittedAt, cameraFitted);
        for (var i = 0; i < _ticks.Length; i++)
        {
            if (!_ticks[i] && Current.Objectives[i].Done(state))
                return true;
        }

        return false;
    }

    private void MoveOn()
    {
        HintShown = false;

        if (Index + 1 >= _beats.Count)
        {
            Stage = DirectorStage.Finished;
            return;
        }

        Index++;
        Stage = DirectorStage.Briefing;
        _ticks = new bool[Current.Objectives.Count];
    }

    /// <summary>
    /// What a checkpoint must keep of this director. The ticks and the hint are left out on purpose,
    /// because a checkpoint is taken as a beat opens.
    /// </summary>
    public DirectorMemory Remember() => new(Index, LeadSubmittedAt);

    /// <summary>
    /// Put this director back where <paramref name="memory"/> was taken, on that beat's briefing
    /// with nothing ticked and no hint shown. Everything is checked before anything is assigned, so a
    /// refused restore leaves the director where it stood. The observation it last read is dropped,
    /// because it is a snapshot of a world the caller has just replaced.
    /// </summary>
    /// <exception cref="ArgumentException">The memory does not fit this director's beats.</exception>
    public void Restore(DirectorMemory memory)
    {
        if (memory.Index < 0 || memory.Index >= _beats.Count)
            throw new ArgumentException($"The memory stands on beat {memory.Index}, and the director has {_beats.Count} beats.");
        if (memory.LeadSubmittedAt < 0)
            throw new ArgumentException($"The memory has the lead submitted at tick {memory.LeadSubmittedAt}, before time began.");

        LeadSubmittedAt = memory.LeadSubmittedAt;
        Index = memory.Index;
        Stage = DirectorStage.Briefing;
        HintShown = false;
        _ticks = new bool[Current.Objectives.Count];
        _snapshot = null;
    }
}
