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
/// The state is session-lifetime and is never saved.
/// </summary>
public sealed class DemoDirector
{
    private readonly IReadOnlyList<Beat> _beats;
    private bool[] _ticks;

    public DemoDirector(IReadOnlyList<Beat> beats)
    {
        if (beats.Count == 0)
            throw new ArgumentException("A director needs at least one beat to walk.");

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
    /// Latch every objective of the current beat the snapshot shows done, and advance if the beat
    /// is being tracked and every one is now ticked. True only when this call advanced a beat.
    /// </summary>
    public bool Observe(WorldSnapshot snapshot)
    {
        if (Stage == DirectorStage.Finished)
            return false;

        for (var i = 0; i < _ticks.Length; i++)
        {
            if (!_ticks[i] && Current.Objectives[i].Done(snapshot))
                _ticks[i] = true;
        }

        if (Stage != DirectorStage.Tracking || _ticks.Any(t => !t))
            return false;

        MoveOn();
        return true;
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
}
