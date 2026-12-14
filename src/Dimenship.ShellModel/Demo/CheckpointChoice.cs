namespace Dimenship.ShellModel.Demo;

/// <summary>
/// One shipped checkpoint as the presenter's keys see it: the visit and beat in its stem, and
/// whether the director had judged a trip Recorded by then. The first two are all a stem says. The
/// third is what tells a debrief that read Spotted from one that read Recorded, and the fix from
/// the same beat visited after a second failure.
/// </summary>
/// <param name="Visit">The visit number in the stem, unique per checkpoint.</param>
/// <param name="BeatId">The beat the checkpoint was taken at.</param>
/// <param name="Recorded">Whether the director had judged a trip Recorded at that point.</param>
public sealed record CheckpointEntry(int Visit, string BeatId, bool Recorded)
{
    /// <summary>The stem of this checkpoint's two files.</summary>
    public string Stem => DemoCheckpoint.StemOf(Visit, BeatId);
}

/// <summary>
/// Which checkpoint a presenter's jump lands on. The shipped files follow one path (spotted once,
/// fixed once, then recorded), and the director's visit count equals a stem's number only on that
/// path. After a second failure the visits run on (debrief 10, fix 11, debrief 12), and after a fix
/// made before the first launch the evidence plate is visit 9: a jump keyed by visit alone then
/// reset the debrief to a file that reads Recorded, or the fix to the end of the demo. The choice
/// is by the beat on screen and whether the recording has been recorded, and the visit only breaks a
/// tie between files that agree on both.
/// </summary>
public static class CheckpointChoice
{
    /// <summary>
    /// Whether a director's memory has judged a trip Recorded. Needs a debrief on record, and
    /// more trips judged than failed: a recording ends the loop, so at most one attempt succeeds.
    /// Read from the memory, which a file carries, because the outcome itself is never stored.
    /// </summary>
    public static bool Recorded(DirectorMemory memory) =>
        memory.LastDebrief is not null && memory.Attempts > memory.Failures;

    /// <summary>
    /// The checkpoint to reset to for the beat on screen: among entries of that beat and that
    /// recorded state, the latest at or before <paramref name="visit"/>, else the earliest. Null
    /// when no checkpoint was taken at the beat in that state, so a reset never lands on another
    /// beat.
    /// </summary>
    public static CheckpointEntry? For(
        IReadOnlyList<CheckpointEntry> entries, string beatId, bool recorded, int visit)
    {
        var candidates = entries.Where(entry => entry.BeatId == beatId && entry.Recorded == recorded).ToList();
        return candidates.Where(entry => entry.Visit <= visit).MaxBy(entry => entry.Visit)
            ?? candidates.MinBy(entry => entry.Visit);
    }

    /// <summary>
    /// The entry a step lands on from one already resolved: the one whose visit is
    /// <paramref name="delta"/> away, or null at either end of the demo.
    /// </summary>
    public static CheckpointEntry? Step(IReadOnlyList<CheckpointEntry> entries, CheckpointEntry from, int delta) =>
        entries.FirstOrDefault(entry => entry.Visit == from.Visit + delta);
}
