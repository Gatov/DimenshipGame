namespace Dimenship.ShellModel.Demo;

/// <summary>One beat's stay on screen, in frame milliseconds, and the part of it the game spent and not the presenter.</summary>
public sealed record BeatSpan(string BeatId, long StartMs, long EndMs, long WaitingMs);

/// <summary>A stretch in which the presenter was awaited, nothing was revealing and no craft was animated: a screen that did not move.</summary>
public sealed record StillRun(string BeatId, long StartMs, long LengthMs);

/// <summary>
/// The record of one rehearsal, fed one <see cref="DemoGlance"/> per frame by the autopilot and read
/// by <see cref="RehearsalReport"/>. It holds no clock: every time it knows is the frame time it is
/// handed, the sum of process deltas, so a run written to a movie at a fixed frame rate reports
/// what a live run reports, where a wall clock would call a slow encode a slow demo.
/// <para>
/// <b>An interval is judged by the glance at its start.</b> The time between two calls belongs to
/// the beat, the waiting and the still run the earlier call described, because that is what was on
/// screen throughout it; crediting it to the later glance would bill a beat's last second to the
/// beat that replaced it. Once the demo has finished or the autopilot has stopped, further calls are
/// ignored, so a game that keeps running after its end cannot lengthen a finished record.
/// </para>
/// <para>
/// <b>Every time it gives counts from the first frame it took in</b>, which is the intro's first, and
/// not from the clock it is handed, which starts with the process. The table's rows are durations
/// and start there in effect, so a finding's "at 1:35" that counted from the process start read a
/// couple of seconds later than the table's own cumulative time, for the start screen and the
/// shell's loading, which are not the demo.
/// </para>
/// </summary>
public sealed class RehearsalLog
{
    private readonly List<BeatSpan> _closed = new();
    private readonly List<long> _reveals = new();
    private readonly List<StillRun> _stills = new();

    /// <summary>The clock's reading at the first frame taken in, which every time the log gives is counted from.</summary>
    private long? _origin;

    private DemoGlance? _previous;
    private bool _previousWaiting;
    private long _lastMs;
    private bool _stopped;

    private string _spanBeat = "";
    private long _spanStart;
    private long _spanWaiting;
    private bool _spanOpen;

    private long? _revealStart;

    private StillRun? _still;

    /// <summary>
    /// Every beat shown, in order. A beat still open when the log ended (a stop, or a run that never
    /// finished) is listed to the last frame seen, so an incomplete report shows how far it got.
    /// </summary>
    public IReadOnlyList<BeatSpan> Beats
    {
        get
        {
            if (!_spanOpen)
            {
                return _closed;
            }

            var all = new List<BeatSpan>(_closed) { new(_spanBeat, _spanStart, _lastMs, _spanWaiting) };
            return all;
        }
    }

    /// <summary>
    /// How long each briefing panel took to reveal, in the order shown and debriefs included, since a
    /// debrief is a briefing on the same glass. A plate is not a briefing and is not counted. A reveal
    /// the log stopped in the middle of is left out: a length nobody saw end is no measurement.
    /// </summary>
    public IReadOnlyList<long> BriefingRevealMs => _reveals;

    /// <summary>Every still run, whatever its length; the report decides which are long enough to matter.</summary>
    public IReadOnlyList<StillRun> Stills
    {
        get
        {
            if (_still is null)
            {
                return _stills;
            }

            return new List<StillRun>(_stills) { _still };
        }
    }

    /// <summary>The director finished the demo.</summary>
    public bool Finished { get; private set; }

    /// <summary>
    /// Why the autopilot could not go on, if it could not: the step it was taking, the reason, the
    /// beat last on screen and the frame time, counted from the first frame taken in. Null for a run
    /// that finished or is still going.
    /// </summary>
    public (string Step, string Reason, string BeatId, long AtMs)? Stopped { get; private set; }

    /// <summary>The frame time of the last call taken in, counted from the first.</summary>
    public long EndMs => _lastMs;

    /// <summary>
    /// Takes in one frame. <paramref name="frameMs"/> is the rehearsal's own running frame time and
    /// <paramref name="presenterWaiting"/> is whether the autopilot is, this frame, at a point where
    /// a presenter would have to act. The first call gives no duration, because nothing precedes it.
    /// </summary>
    public void Observe(long frameMs, DemoGlance glance, bool presenterWaiting)
    {
        if (Finished || _stopped)
        {
            return;
        }

        _origin ??= frameMs;
        frameMs -= _origin.Value;

        if (_previous is not null)
        {
            Credit(frameMs - _lastMs, _previous, _previousWaiting);
        }

        _lastMs = frameMs;

        var revealingBriefing = glance.Briefing && glance.Revealing;
        if (revealingBriefing && _revealStart is null)
        {
            _revealStart = frameMs;
        }
        else if (!revealingBriefing && _revealStart is not null)
        {
            _reveals.Add(frameMs - _revealStart.Value);
            _revealStart = null;
        }

        if (glance.Finished)
        {
            CloseSpan(frameMs);
            CloseStill();
            Finished = true;
            _previous = glance;
            return;
        }

        if (!_spanOpen || glance.BeatId != _spanBeat)
        {
            CloseSpan(frameMs);
            _spanBeat = glance.BeatId;
            _spanStart = frameMs;
            _spanWaiting = 0;
            _spanOpen = true;
        }

        _previous = glance;
        _previousWaiting = presenterWaiting;
    }

    /// <summary>
    /// Records that the autopilot could not take a step, and ends the log there. The beat is the one
    /// of the latest glance, so the report names where a rehearsal stuck and not where it began.
    /// </summary>
    public void Stop(string step, string reason)
    {
        if (Finished || _stopped)
        {
            return;
        }

        _stopped = true;
        CloseStill();
        Stopped = (step, reason, _previous?.BeatId ?? "", _lastMs);
    }

    private void Credit(long ms, DemoGlance earlier, bool earlierWaiting)
    {
        if (ms <= 0)
        {
            return;
        }

        var game = earlier.Revealing || earlier.TripShown;
        if (game)
        {
            _spanWaiting += ms;
        }

        var still = earlierWaiting && !game;
        if (!still)
        {
            CloseStill();
        }
        else if (_still is not null && _still.BeatId == earlier.BeatId)
        {
            _still = _still with { LengthMs = _still.LengthMs + ms };
        }
        else
        {
            CloseStill();
            _still = new StillRun(earlier.BeatId, _lastMs, ms);
        }
    }

    private void CloseSpan(long endMs)
    {
        if (!_spanOpen)
        {
            return;
        }

        _closed.Add(new BeatSpan(_spanBeat, _spanStart, endMs, _spanWaiting));
        _spanOpen = false;
    }

    private void CloseStill()
    {
        if (_still is null)
        {
            return;
        }

        _stills.Add(_still);
        _still = null;
    }
}
