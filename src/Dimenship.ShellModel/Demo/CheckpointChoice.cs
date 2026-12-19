namespace Dimenship.ShellModel.Demo;

/// <summary>One shipped checkpoint as the presenter's keys see it: the beat it was taken at and that beat's place in the demo.</summary>
public sealed record CheckpointEntry(int Index, string BeatId)
{
    /// <summary>The stem of this checkpoint's two files.</summary>
    public string Stem => DemoCheckpoint.StemOf(Index, BeatId);
}

/// <summary>
/// Which checkpoint a presenter's jump lands on. The demo enters each beat once, so the beat on
/// screen names its checkpoint. While a failed trip looped back through a debrief, one beat had
/// several and the choice needed the visit and the outcome as well; with no loop there is nothing
/// left to break a tie between.
/// </summary>
public static class CheckpointChoice
{
    /// <summary>The checkpoint to reset to for the beat on screen, or null when none was taken there, so a reset never lands on another beat.</summary>
    public static CheckpointEntry? For(IReadOnlyList<CheckpointEntry> entries, string beatId) =>
        entries.FirstOrDefault(entry => entry.BeatId == beatId);

    /// <summary>The entry <paramref name="delta"/> beats away from one already resolved, or null past either end of the demo.</summary>
    public static CheckpointEntry? Step(IReadOnlyList<CheckpointEntry> entries, CheckpointEntry from, int delta) =>
        entries.FirstOrDefault(entry => entry.Index == from.Index + delta);
}
