namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The shell's half of a demo checkpoint: which beat it was taken at, what the director had learned
/// by then, and the program on the Programs screen. The kernel's save answers for the world and
/// nothing else, and a restored demo that took only the world would put the player back at the
/// right moment with the wrong judgement of every trip already flown.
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
/// <param name="Program">The program in the Programs screen, which the director never holds and the player may have edited.</param>
public sealed record DemoCheckpoint(string BeatId, DirectorMemory Director, MissionProgram Program)
{
    /// <summary>
    /// The file name without its kind: the visit, which is unique per entry where the beat repeats
    /// in a loop, then the beat. A checkpoint's world file and demo file share it.
    /// </summary>
    public string Stem => StemOf(Director.Visit, BeatId);

    /// <summary>The stem a checkpoint taken on <paramref name="visit"/> at <paramref name="beatId"/> is filed under, written here and nowhere else.</summary>
    public static string StemOf(int visit, string beatId) => $"{visit:00}-{beatId}";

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
