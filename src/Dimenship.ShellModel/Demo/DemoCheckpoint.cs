namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The shell's half of a demo checkpoint: which beat it was taken at and what the director had
/// learned by then. The kernel's save answers for the world and nothing else.
/// <para>
/// <see cref="BeatId"/> sits beside <see cref="DirectorMemory.Index"/> on purpose. The index is
/// what the director restores by, and the id is what a person reading the file can check: if the
/// beat list is edited after a recording, the index would quietly land on a different beat, and
/// <see cref="Check"/> exists so that is reported, in words that say to record again, rather than
/// restored.
/// </para>
/// </summary>
/// <param name="BeatId">The id of the beat the checkpoint was taken at.</param>
/// <param name="Director">Where the director stood and what it had seen.</param>
public sealed record DemoCheckpoint(string BeatId, DirectorMemory Director)
{
    /// <summary>
    /// The file name without its kind: the beat's index, so a folder listing reads in the demo's
    /// order, then the beat. A checkpoint's world file and demo file share it.
    /// </summary>
    public string Stem => StemOf(Director.Index, BeatId);

    /// <summary>The stem a checkpoint taken at <paramref name="beatId"/>, beat number <paramref name="index"/>, is filed under, written here and nowhere else.</summary>
    public static string StemOf(int index, string beatId) => $"{index:00}-{beatId}";

    /// <summary>
    /// Whether this checkpoint still names the beat the list has at its index. Returns an error per
    /// disagreement, worded for the person who must act on it: it is the beat list that moved, and
    /// the cure is to re-record.
    /// </summary>
    public IReadOnlyList<string> Check(IReadOnlyList<Beat> beats)
    {
        var index = Director.Index;
        if (index < 0 || index >= beats.Count)
        {
            return new[]
            {
                $"checkpoint {Stem} names beat '{BeatId}' at index {index}, outside the beat list of {beats.Count}; re-record the checkpoints",
            };
        }

        if (beats[index].Id != BeatId)
        {
            return new[]
            {
                $"checkpoint {Stem} names beat '{BeatId}' at index {index}, where the beat list now has '{beats[index].Id}'; re-record the checkpoints",
            };
        }

        return Array.Empty<string>();
    }
}
