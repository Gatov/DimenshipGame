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
/// <see cref="BeatKind.Debrief"/> beat judges the latest archive trip by the program that trip
/// launched with, never by the program on screen when it landed: a player who fixes the program
/// while the craft is away has not yet tested the fix.
/// </para>
/// The state is session-lifetime and is never saved.
/// </summary>
public sealed class DemoDirector
{
    private readonly IReadOnlyList<Beat> _beats;
    private readonly DebriefSource? _debrief;

    /// <summary>Each archive trip seen, with the program handed in on the call that first saw it.</summary>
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

        _beats = beats;
        _debrief = debrief;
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

    /// <summary>The latest trip judged, or null before the first debrief.</summary>
    public DebriefRecord? LastDebrief { get; private set; }

    /// <summary>
    /// Whether the fix hint is on offer: the latest trip failed and so did one before it. The first
    /// failure is the demo's point and is left to the player to read in the trace, and a recovery
    /// needs no hint, so neither offers one.
    /// </summary>
    public bool DebriefHintAvailable =>
        LastDebrief is { Failures: >= 2, Outcome.Kind: not OutcomeKind.Recovered };

    /// <summary>
    /// The player has read the beat. A beat with nothing to track moves on, and one with
    /// objectives starts tracking them. Nothing happens once tracking or finished.
    /// </summary>
    public void Acknowledge()
    {
        if (Stage != DirectorStage.Briefing)
            return;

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
    /// Record any archive trip not seen before against <paramref name="program"/>, latch every
    /// objective of the current beat the state shows done, and advance if the beat is being tracked
    /// and every one is now ticked. True only when this call advanced a beat.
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

        if (Stage != DirectorStage.Tracking || _ticks.Any(t => !t))
            return false;

        MoveOn();
        return true;
    }

    private DemoState State() =>
        new(_snapshot!, _program, _programOpen, new HashSet<MissionId>(_debriefed), LastDebrief);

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

    private void MoveOn()
    {
        HintShown = false;

        // Evaluated against the last observation. Before any, there is nothing to read, so the
        // following beat is taken rather than a jump decided blind.
        var target = _snapshot is null ? null : Current.Next?.Invoke(State());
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
        if (outcome.Kind != OutcomeKind.Recovered)
            _failures++;

        foreach (var (key, trip) in _captured)
        {
            if (key <= latest.Value)
                _debriefed.Add(trip.Id);
        }

        LastDebrief = new DebriefRecord(latest, outcome, _attempts, _failures);
    }
}
